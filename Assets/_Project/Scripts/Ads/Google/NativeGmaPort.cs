#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
#nullable enable
using System;
using System.Collections.Generic;
using GoogleMobileAds.Api;
using GoogleMobileAds.Mediation.UnityAds.Api;
using GoogleMobileAds.Ump.Api;

namespace AF.Ads.Google
{
    /// <summary>
    /// <see cref="IGmaPort"/> sobre el plugin Google Mobile Ads 11.5.0 (<c>play-services-ads</c> 25.4.0 y UMP 4.0.0; D-049). Solo en un
    /// teléfono Android o en el iPhone (el mismo API de C#; fase M3 de <c>mac-ios.md</c>): el editor y los tests usan <see cref="FakeGmaPort"/>. Los avisos del SDK (que pueden llegar en otro hilo) se
    /// encolan y se entregan en <see cref="Pump"/>, en el hilo principal. Nunca escribe el UID ni los bloques en los logs.
    /// <see cref="Dispose"/> (al irse la escena; observación 3 de la prueba de la 1.2.1) destruye los anuncios cargados y suelta al
    /// oyente: el plugin guarda en Java las llamadas de vuelta de cada anuncio (y, con ellas, este puerto), así que sin eso cada cambio
    /// de idioma dejaba viva la escena anterior entera.
    /// </summary>
    public sealed class NativeGmaPort : IGmaPort, IDisposable
    {
        private readonly GoogleAdUnits _units;
        private readonly Queue<Action> _queue = new Queue<Action>();
        private readonly object _lock = new object();
        private RewardedAd? _rewarded;
        private InterstitialAd? _interstitial;
        private int _queued; // lectura sin candado en Pump: evita entrar en el candado cada fotograma
        private volatile bool _disposed;

        /// <summary>Crea el puerto con <paramref name="units"/>; no toca el SDK hasta la primera llamada.</summary>
        public NativeGmaPort(GoogleAdUnits units)
        {
            _units = units ?? throw new ArgumentNullException(nameof(units));
        }

        /// <inheritdoc />
        public IGmaListener? Listener { get; set; }

        /// <inheritdoc />
        public bool PrivacyOptionsRequired =>
            ConsentInformation.PrivacyOptionsRequirementStatus == PrivacyOptionsRequirementStatus.Required;

        /// <inheritdoc />
        public void SetRequestConfiguration(bool underAgeOfConsent)
        {
            MobileAds.SetRequestConfiguration(new RequestConfiguration
            {
                MaxAdContentRating = MaxAdContentRating.G, // D-029, todas las bandas
                TagForUnderAgeOfConsent = underAgeOfConsent ? TagForUnderAgeOfConsent.True : TagForUnderAgeOfConsent.Unspecified,
            });
        }

        /// <inheritdoc />
        public void SetMediationConsent(bool? hasUserConsent, bool? doNotSell)
        {
            // Unity Ads 4.20.1 por el paquete de mediación 3.21.1 (D-049, añadido del 2026-10-27): su MetaData, antes de Initialize.
            try
            {
                if (hasUserConsent.HasValue)
                {
                    UnityAds.SetConsentMetaData("gdpr.consent", hasUserConsent.Value);
                }

                if (doNotSell.HasValue)
                {
                    UnityAds.SetConsentMetaData("privacy.consent", !doNotSell.Value); // CCPA y estados de EE. UU.
                }
            }
            catch (Exception)
            {
                // Sin la clase de Unity Ads en el APK: AdMob sigue; Unity Ads no se inicia sin el adaptador.
                UnityEngine.Debug.LogWarning("[AF.Ads] Unity Ads: no se pudo fijar el consentimiento de mediación");
            }
        }

        /// <inheritdoc />
        public void RequestConsent(bool underAgeOfConsent)
        {
            var parameters = new ConsentRequestParameters { TagForUnderAgeOfConsent = underAgeOfConsent };
            ConsentInformation.Update(parameters, updateError => Enqueue(() =>
            {
                if (updateError != null)
                {
                    ResolveConsent(); // sin red: CanRequestAds dice si vale el consentimiento de una sesión anterior
                    return;
                }

                ConsentForm.LoadAndShowConsentFormIfRequired(formError => Enqueue(ResolveConsent));
            }));
        }

        /// <inheritdoc />
        public bool ShowPrivacyOptionsForm()
        {
            ConsentForm.ShowPrivacyOptionsForm(_ => { });
            return true;
        }

        /// <inheritdoc />
        public void Initialize()
        {
            MobileAds.Initialize(_ => Enqueue(() => Listener?.OnInitialized()));
        }

        /// <inheritdoc />
        public void Load(GmaAdKind kind, bool nonPersonalized, bool restrictedDataProcessing)
        {
            var request = new AdRequest();
            if (nonPersonalized)
            {
                request.Extras.Add("npa", "1"); // 13-17, sin consentimiento de personalizados o sin país (08 §7)
            }

            if (restrictedDataProcessing)
            {
                request.Extras.Add("rdp", "1"); // T-L5: 13-17 con el país legal US, tratamiento restringido de datos ([F28])
            }

            string unit = _units.For(kind);
            if (kind == GmaAdKind.Rewarded)
            {
                RewardedAd.Load(unit, request, (ad, error) =>
                {
                    if (_disposed)
                    {
                        ad?.Destroy(); // llegó con la escena ya ida: nadie lo enseñará
                        return;
                    }

                    Enqueue(() => OnRewardedLoaded(ad, error));
                });
            }
            else
            {
                InterstitialAd.Load(unit, request, (ad, error) =>
                {
                    if (_disposed)
                    {
                        ad?.Destroy();
                        return;
                    }

                    Enqueue(() => OnInterstitialLoaded(ad, error));
                });
            }
        }

        /// <inheritdoc />
        public bool IsReady(GmaAdKind kind)
        {
            return kind == GmaAdKind.Rewarded
                ? _rewarded != null && _rewarded.CanShowAd()
                : _interstitial != null && _interstitial.CanShowAd();
        }

        /// <inheritdoc />
        public void Show(GmaAdKind kind, string? userId, string? customData)
        {
            if (kind == GmaAdKind.Rewarded)
            {
                RewardedAd? ad = _rewarded;
                if (ad == null)
                {
                    Listener?.OnAdEvent(kind, GmaAdEvent.DisplayFailed);
                    return;
                }

                // SSV de AdMob (08 §10.2; D-049): solo con UID y nonce; sin ellos no se fija nada (el callback llegaría vacío).
                if (customData != null && userId != null)
                {
                    ad.SetServerSideVerificationOptions(new ServerSideVerificationOptions { UserId = userId, CustomData = customData });
                }
                ad.Show(_ => Enqueue(() => Listener?.OnAdEvent(GmaAdKind.Rewarded, GmaAdEvent.RewardReceived)));
            }
            else
            {
                InterstitialAd? ad = _interstitial;
                if (ad == null)
                {
                    Listener?.OnAdEvent(kind, GmaAdEvent.DisplayFailed);
                    return;
                }

                ad.Show();
            }
        }

        /// <inheritdoc />
        public void Pump()
        {
            if (System.Threading.Volatile.Read(ref _queued) == 0)
            {
                return;
            }

            while (true)
            {
                Action next;
                lock (_lock)
                {
                    if (_queue.Count == 0)
                    {
                        _queued = 0;
                        return;
                    }

                    next = _queue.Dequeue();
                }

                next();
            }
        }

        /// <summary>
        /// La escena se va: sin oyente, sin avisos pendientes y con los anuncios cargados destruidos (el plugin suelta sus llamadas de
        /// vuelta). Un anuncio que termine de cargar después se destruye al llegar. Hilo principal.
        /// </summary>
        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            Listener = null;
            lock (_lock)
            {
                _queue.Clear();
                _queued = 0;
            }

            RewardedAd? rewarded = _rewarded;
            InterstitialAd? interstitial = _interstitial;
            _rewarded = null;
            _interstitial = null;
            try
            {
                rewarded?.Destroy();
                interstitial?.Destroy();
            }
            catch (Exception)
            {
                // el plugin ya no está: nada que soltar
            }
        }

        private void Enqueue(Action action)
        {
            if (_disposed)
            {
                return; // nadie bombea ya la cola: no se guarda nada que retenga la escena
            }

            lock (_lock)
            {
                _queue.Enqueue(action);
                _queued = 1;
            }
        }

        private void ResolveConsent()
        {
            Listener?.OnConsentResolved(ConsentInformation.CanRequestAds());
        }

        private void OnRewardedLoaded(RewardedAd? ad, LoadAdError? error)
        {
            if (error != null || ad == null)
            {
                Listener?.OnAdEvent(GmaAdKind.Rewarded, GmaAdEvent.LoadFailed);
                return;
            }

            _rewarded?.Destroy();
            _rewarded = ad;
            ad.OnAdFullScreenContentClosed += () => Enqueue(() => OnClosed(GmaAdKind.Rewarded, ad));
            ad.OnAdFullScreenContentFailed += _ => Enqueue(() => OnFailed(GmaAdKind.Rewarded, ad));
            ad.OnAdPaid += value => Enqueue(() => OnPaid(GmaAdKind.Rewarded, ad.GetResponseInfo, value));
            Listener?.OnAdEvent(GmaAdKind.Rewarded, GmaAdEvent.Loaded);
        }

        private void OnInterstitialLoaded(InterstitialAd? ad, LoadAdError? error)
        {
            if (error != null || ad == null)
            {
                Listener?.OnAdEvent(GmaAdKind.Interstitial, GmaAdEvent.LoadFailed);
                return;
            }

            _interstitial?.Destroy();
            _interstitial = ad;
            ad.OnAdFullScreenContentClosed += () => Enqueue(() => OnClosed(GmaAdKind.Interstitial, ad));
            ad.OnAdFullScreenContentFailed += _ => Enqueue(() => OnFailed(GmaAdKind.Interstitial, ad));
            ad.OnAdPaid += value => Enqueue(() => OnPaid(GmaAdKind.Interstitial, ad.GetResponseInfo, value));
            Listener?.OnAdEvent(GmaAdKind.Interstitial, GmaAdEvent.Loaded);
        }

        private void OnClosed(GmaAdKind kind, object ad)
        {
            Release(kind, ad);
            Listener?.OnAdEvent(kind, GmaAdEvent.Closed);
        }

        private void OnFailed(GmaAdKind kind, object ad)
        {
            Release(kind, ad);
            Listener?.OnAdEvent(kind, GmaAdEvent.DisplayFailed);
        }

        /// <summary>Un anuncio de Google se muestra una sola vez: tras cerrarse o fallar se destruye.</summary>
        private void Release(GmaAdKind kind, object ad)
        {
            if (kind == GmaAdKind.Rewarded && ReferenceEquals(_rewarded, ad))
            {
                _rewarded!.Destroy();
                _rewarded = null;
            }
            else if (kind == GmaAdKind.Interstitial && ReferenceEquals(_interstitial, ad))
            {
                _interstitial!.Destroy();
                _interstitial = null;
            }
        }

        private void OnPaid(GmaAdKind kind, Func<ResponseInfo> responseInfo, AdValue? value)
        {
            if (value == null)
            {
                return;
            }

            string source = string.Empty;
            try
            {
                source = responseInfo()?.GetLoadedAdapterResponseInfo()?.AdSourceName ?? string.Empty;
            }
            catch (Exception)
            {
                // el anuncio ya se destruyó: la impresión sale sin la red
            }

            Listener?.OnPaid(kind, source, value.Value, value.CurrencyCode ?? string.Empty);
        }
    }
}
#endif
