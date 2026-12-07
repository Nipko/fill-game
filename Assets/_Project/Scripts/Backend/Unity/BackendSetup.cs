#nullable enable
using System;
using AF.Backend.Auth;
using AF.Backend.Firebase;
using AF.Platform;
using UnityEngine;

namespace AF.Backend.Unity
{
    /// <summary>
    /// URL base del backend compilada por entorno (plan §7; B7: nunca en Remote Config). La de dev es la del API de dev desplegado
    /// (<c>execute-api</c>, que no es secreta; D-035, añadido de F3-1 y F3-2, y <c>docs/dev/traspaso/codex-estado.md</c>, «Dev
    /// desplegado y comprobado»); la de prod, el dominio propio <c>api.tintalu.com</c> delante del API de prod (<c>-c domainExtras=api</c>,
    /// fase 0 de <c>docs/dev/plan-backend-portable.md</c>): una mudanza del backend es un cambio de DNS, no una versión nueva de la app.
    /// Las versiones hasta la 1.2.2 siguen con el host <c>execute-api</c>, que se mantiene activo. El <b>editor</b> no usa ninguna:
    /// sin Firebase no hay tokens (08 §2.1, principio 6), así que siempre va con <see cref="FakeBackendClient"/>. Un build de
    /// desarrollo sin la configuración de Firebase (sin <c>google-services.json</c>) también sigue con el falso
    /// (<see cref="BackendFactory"/>), y un release sin URL o sin Firebase usa <see cref="UnavailableBackendClient"/>, que nunca concede nada.
    /// Un release con el <c>applicationId</c> provisional (<see cref="ProvisionalApplicationId"/>: el ensayo <c>-afRehearsal</c>, que
    /// lleva la configuración de Firebase de dev) no usa la de prod: el autorizador de prod rechazaría sus tokens; sigue sin backend,
    /// como antes del añadido del 2026-10-28.
    /// </summary>
    public static class BackendEndpoints
    {
        /// <summary>Entorno dev (<c>DEVELOPMENT_BUILD</c> en el teléfono): el API de dev en AWS (<c>sa-east-1</c>).</summary>
        public const string Dev = "https://4tbucfarv9.execute-api.sa-east-1.amazonaws.com";

        /// <summary>
        /// Entorno prod (release con el <c>applicationId</c> definitivo): <c>api.tintalu.com</c>, el dominio propio del API de prod
        /// (hoy en AWS, <c>sa-east-1</c>: salida <c>ApiDnsRecord</c> del stack <c>AfProdApi</c>; D-035). Solo acepta tokens del proyecto
        /// de Firebase <c>tintalu</c>. Antes, el host <c>execute-api</c> de la salida <c>ApiUrl</c> (añadido de D-035 del 2026-10-27).
        /// </summary>
        public const string Prod = "https://api.tintalu.com";

        /// <summary>El <c>applicationId</c> provisional de los builds de prueba (regla dura 6), también del ensayo de release.</summary>
        public const string ProvisionalApplicationId = "com.amazonfill.dev";

        /// <summary>Build de desarrollo: el editor o un build con <c>DEVELOPMENT_BUILD</c> (<c>BuildDev</c>).</summary>
        public static bool IsDevelopment
        {
            get
            {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                return true;
#else
                return false;
#endif
            }
        }

        /// <summary>Es el editor (ARM64 o x64): sin Firebase, nunca llama al API.</summary>
        public static bool IsEditor
        {
            get
            {
#if UNITY_EDITOR
                return true;
#else
                return false;
#endif
            }
        }

        /// <summary>URL base del entorno de este build (vacía en el editor y en un release con el ID provisional).</summary>
        public static string Current => IsEditor ? "" : For(IsDevelopment, Application.identifier);

        /// <summary>
        /// URL fuera del editor: <see cref="Dev"/> en desarrollo; en release, <see cref="Prod"/> salvo con el <c>applicationId</c>
        /// provisional (el ensayo), que se queda sin URL (<see cref="BackendMode.Unavailable"/>).
        /// </summary>
        internal static string For(bool development, string? applicationId)
        {
            if (development)
            {
                return Dev;
            }

            return string.Equals(applicationId, ProvisionalApplicationId, StringComparison.Ordinal) ? "" : Prod;
        }

        /// <summary>Cliente que toca en este build (<see cref="BackendEndpoint.Choose"/>).</summary>
        public static BackendMode Mode => BackendEndpoint.Choose(Current, IsDevelopment);
    }

    /// <summary>
    /// Crea el <see cref="IBackendClient"/> del build. Con <see cref="BackendMode.Http"/> usa los proveedores de tokens que reciba o,
    /// si no recibe ninguno, los reales de Firebase Auth y App Check (F3-6; <see cref="FirebaseTokenProviders"/>), que solo existen
    /// en el teléfono con la configuración de Firebase. Sin proveedores, un build de desarrollo sigue con <see cref="FakeBackendClient"/>
    /// y un release no concede nada (<see cref="UnavailableBackendClient"/>).
    /// </summary>
    public static class BackendFactory
    {
        /// <summary>
        /// Cliente para <see cref="BackendEndpoints.Mode"/>; llámalo desde el hilo principal (los reintentos vuelven a él).
        /// </summary>
        /// <param name="clock">Reloj del juego (para el <c>ts</c> del cliente falso).</param>
        /// <param name="serverDate">Recibe la cabecera <c>Date</c> de cada respuesta (puede ser null).</param>
        /// <param name="auth">Proveedor del ID token; null = el real de Firebase, si lo hay.</param>
        /// <param name="integrity">Proveedor del token de App Check; null = el real de Firebase, si lo hay.</param>
        public static IBackendClient Create(IClock clock, ServerDateTracker? serverDate, IAuthTokenProvider? auth, IIntegrityTokenProvider? integrity)
        {
            if (auth == null && integrity == null && FirebaseTokenProviders.TryGet(out IAuthTokenProvider? realAuth, out IIntegrityTokenProvider? realIntegrity))
            {
                auth = realAuth;
                integrity = realIntegrity;
            }

            return Create(BackendEndpoints.Mode, BackendEndpoints.Current, BackendEndpoints.IsDevelopment, clock, serverDate, auth, integrity);
        }

        internal static IBackendClient Create(
            BackendMode mode, string baseUrl, bool development, IClock clock, ServerDateTracker? serverDate, IAuthTokenProvider? auth,
            IIntegrityTokenProvider? integrity)
        {
            if (clock == null)
            {
                throw new ArgumentNullException(nameof(clock));
            }

            switch (mode)
            {
                case BackendMode.Fake:
                    return new FakeBackendClient(clock);
                case BackendMode.Http:
                    if (auth == null || integrity == null)
                    {
                        // Sin Firebase en el build (sin google-services.json) no se puede llamar a la API: en desarrollo, el falso de
                        // siempre; en release, nada (no se podría acreditar ninguna compra).
                        return development ? new FakeBackendClient(clock) : (IBackendClient)new UnavailableBackendClient();
                    }

                    return new HttpBackendClient(baseUrl, new UnityWebRequestTransport(), auth, integrity, new SynchronizationContextScheduler(), serverDate);
                default:
                    return new UnavailableBackendClient();
            }
        }
    }
}
