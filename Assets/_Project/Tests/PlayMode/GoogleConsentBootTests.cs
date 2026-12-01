#nullable enable
using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using AF.Ads;
using AF.Economy;
using AF.GameFlow;
using AF.Localization;
using AF.Platform;
using AF.Save;
using AF.UI;
using NUnit.Framework;
using UnityEngine.TestTools;

namespace AF.Tests.PlayMode
{
    /// <summary>
    /// AdMob directo (Google Mobile Ads) en la escena <c>Game</c> real con el SDK falso (D-049; 08 §2.3 y §7; D-033 B12): el arranque
    /// crea el proveedor de Google pero no lo toca hasta la edad y el consentimiento; después, <c>SetRequestConfiguration</c>, UMP y
    /// solo entonces <c>MobileAds.Initialize</c>; con &lt;13 ninguna llamada (tampoco en el arranque siguiente); con 13-17,
    /// <c>TagForUnderAgeOfConsent</c> y <c>npa</c>.
    /// </summary>
    public sealed class GoogleConsentBootTests
    {
        private static readonly DateTime T0 = new DateTime(2026, 10, 25, 15, 0, 0, DateTimeKind.Utc);

        private FakeGmaPort _port = new FakeGmaPort();
        private int _created;

        [SetUp]
        public void SetUp()
        {
            _port = new FakeGmaPort { AutoConsent = true, AutoInitialize = true, AutoFill = true };
            _created = 0;
            GameBootstrap.ConsentEnabledOverride = true;
            GameBootstrap.SimCountryOverride = new ManualSimCountry("CO");
            LaunchOptions.ClockOverride = new ManualClock(T0, TimeSpan.FromHours(-5));
            GameBootstrap.AdProviderOverride = (profile, clock) =>
            {
                _created++;
                return new GoogleAdService(_port, clock, () => null, () => profile.Progress.NextLevel);
            };
        }

        [TearDown]
        public void TearDown()
        {
            LaunchOptions.Reset();
            GameBootstrap.ResetConsentOverrides();
            GameBootstrap.ResetSessionOverrides();
            GameBootstrap.ResetTelemetryOverrides();
            GameBootstrap.ResetCloudOverrides();
        }

        private static Profile ProfileWith(ConsentRecord consent)
        {
            Profile profile = Wallet.NewProfile(new ManualClock(T0));
            profile.Progress.NextLevel = 4;
            profile.Progress.MaxLevel = 3;
            profile.Consent = consent;
            return profile;
        }

        [UnityTest]
        public IEnumerator FirstRun_GoogleStartsOnlyAfterConsent_UmpBeforeInitialize()
        {
            yield return PlayModeHelpers.LoadAppWithConsent(new MemoryProfileStore());
            GameBootstrap boot = GameBootstrap.Current!;
            Assert.That(_created, Is.EqualTo(1), "el arranque crea el proveedor de Google");
            Assert.That(_port.Calls, Is.Empty, "nada antes de consentir (08 §2.3)");

            boot.ConsentView!.AgeButton(AgeBand.Adult).onClick.Invoke();
            yield return null;
            Assert.That(_port.Calls, Is.Empty, "la edad sola no basta: falta el consentimiento");
            boot.ConsentView.AcceptAllButton.onClick.Invoke();
            yield return PlayModeHelpers.WaitFor(() => boot.App!.Screen != AppScreen.Boot, "la primera pantalla tras el consentimiento");

            Assert.That(_port.Initializations, Is.EqualTo(1));
            int config = _port.Calls.IndexOf("config:tfua=false");
            int ump = _port.Calls.IndexOf("ump:tfua=false");
            int init = _port.Calls.IndexOf("init");
            Assert.That(config, Is.EqualTo(0));
            Assert.That(ump, Is.InRange(config + 1, init - 1), "UMP antes de MobileAds.Initialize");
            Assert.That(_port.Pumps, Is.GreaterThan(0), "el arranque entrega los avisos del SDK cada fotograma");
        }

        [UnityTest]
        public IEnumerator Under13_NeverTouchesGoogle_NorOnTheNextBoot()
        {
            var store = new MemoryProfileStore();
            yield return PlayModeHelpers.LoadAppWithConsent(store);
            GameBootstrap first = GameBootstrap.Current!;
            first.ConsentView!.AgeButton(AgeBand.Under13).onClick.Invoke();
            yield return null;
            Assert.That(first.ConsentBlocked, Is.True);
            yield return PlayModeHelpers.WaitFor(
                () => GameBootstrap.Current != null && GameBootstrap.Current != first && GameBootstrap.Current.ConsentBlocked,
                "el arranque bloqueado tras elegir <13");

            Assert.That(_port.Calls, Is.Empty, "con <13 ninguna línea de Google Ads (D-049)");
            Assert.That(_port.ConsentRequests, Is.EqualTo(0));
            Assert.That(_created, Is.EqualTo(1), "el arranque bloqueado ni siquiera crea los anuncios");
        }

        [UnityTest]
        public IEnumerator Teen_WithASavedDecision_IsUnderAgeAndNonPersonalized()
        {
            var store = new MemoryProfileStore(ProfileWith(new ConsentRecord(LegalProfiles.Co1581, 1, T0, true, true, AgeBand.Teen)));
            yield return PlayModeHelpers.LoadAppWithConsent(store);

            Assert.That(_port.Initializations, Is.EqualTo(1));
            int init = _port.Calls.IndexOf("init");
            Assert.That(_port.Calls.IndexOf("config:tfua=true"), Is.InRange(0, init - 1), "13-17: TagForUnderAgeOfConsent (08 §2.3)");
            Assert.That(_port.Calls.IndexOf("ump:tfua=true"), Is.InRange(0, init - 1));
            Assert.That(_port.Calls, Does.Contain("load:rewarded:npa=true"), "13-17: npa");
            Assert.That(GameBootstrap.Current!.ConsentAds!.MaxAdContentRating, Is.EqualTo("G"));
        }

        /// <summary>
        /// Observación 3 de la prueba de la 1.2.1: en el teléfono, el plugin de Google guarda en Java las llamadas de vuelta de cada
        /// anuncio cargado y, con ellas, el proveedor de la escena; sin soltarlo, cada cambio de idioma dejaba viva la escena anterior
        /// entera (+16 MiB del montón gestionado por cambio). Aquí cada arranque crea su puerto y el test los guarda todos, como el
        /// SDK: al cambiar de idioma, el puerto de la escena anterior se suelta (sin oyente) y ni su proveedor ni su escena siguen vivos.
        /// </summary>
        [UnityTest]
        public IEnumerator ChangingLanguage_ReleasesTheAdsOfThePreviousScene()
        {
            var sdk = new List<FakeGmaPort>(); // lo que el SDK guarda entre escenas
            var services = new List<WeakReference>();
            GameBootstrap.AdProviderOverride = (profile, clock) =>
            {
                var port = new FakeGmaPort { AutoConsent = true, AutoInitialize = true, AutoFill = true };
                sdk.Add(port);
                var service = new GoogleAdService(port, clock, () => null, () => profile.Progress.NextLevel);
                services.Add(new WeakReference(service));
                return service;
            };

            try
            {
                var store = new MemoryProfileStore(ProfileWith(new ConsentRecord(LegalProfiles.Co1581, 1, T0, true, true, AgeBand.Adult)));
                yield return PlayModeHelpers.LoadAppWithConsent(store);
                Assert.That(sdk.Count, Is.EqualTo(1));
                Assert.That(sdk[0].Listener, Is.Not.Null, "con la decisión guardada, el proveedor escucha al SDK");
                var scenes = new List<WeakReference>();

                foreach (string language in new[] { "en", "pt-BR", "es-419" })
                {
                    Track(scenes);
                    int before = GameBootstrap.Current!.GetInstanceID();
                    Assert.That(GameBootstrap.Current.ChooseLanguage(language), Is.True, language);
                    yield return PlayModeHelpers.WaitFor(
                        () => GameBootstrap.Current != null && GameBootstrap.Current.GetInstanceID() != before
                            && GameBootstrap.Current.App != null && GameBootstrap.Current.App.Screen != AppScreen.Boot,
                        "reconstrucción en " + language);
                    yield return null;
                }

                Assert.That(sdk.Count, Is.EqualTo(4), "un proveedor por escena");
                for (int i = 0; i < sdk.Count - 1; i++)
                {
                    Assert.That(sdk[i].Disposals, Is.EqualTo(1), "el puerto de la escena " + i + " se suelta al irse la escena");
                    Assert.That(sdk[i].Listener, Is.Null, "y el SDK ya no llega a su proveedor");
                }

                Assert.That(sdk[sdk.Count - 1].Disposals, Is.Zero, "el de la escena de ahora sigue");
                Assert.That(sdk[sdk.Count - 1].Listener, Is.Not.Null);

                Collect();
                int servicesAlive = 0;
                for (int i = 0; i < services.Count - 1; i++)
                {
                    servicesAlive += services[i].IsAlive ? 1 : 0;
                }

                int scenesAlive = 0;
                foreach (WeakReference w in scenes)
                {
                    scenesAlive += w.IsAlive ? 1 : 0;
                }

                // Márgenes del GC conservador de Mono (un puntero suelto en la pila), como en LanguageMemoryTests.
                Assert.That(servicesAlive, Is.LessThanOrEqualTo(1), "los proveedores de las escenas anteriores no siguen vivos");
                Assert.That(scenesAlive, Is.LessThanOrEqualTo(1), "ni sus escenas");
                Assert.That(GameBootstrap.OldScenesAlive, Is.LessThanOrEqualTo(1), "la cuenta de la sonda (AF_PERF mem en «rebuild»)");
            }
            finally
            {
                GameBootstrap.AdProviderOverride = null;
                LocSetUpFixture.ConfigureEs419();
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void Track(List<WeakReference> scenes)
        {
            scenes.Add(new WeakReference(GameBootstrap.Current!));
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void Collect()
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
        }
    }
}
