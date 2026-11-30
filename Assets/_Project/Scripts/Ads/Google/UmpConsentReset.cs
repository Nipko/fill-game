#nullable enable
using System;

namespace AF.Ads.Google
{
    /// <summary>
    /// Borra el consentimiento que UMP guarda en el teléfono (sus <c>SharedPreferences</c>, con las cadenas <c>IABTCF_*</c>) con
    /// <c>ConsentInformation.Reset()</c> (D-072): tras una restauración desde la copia de seguridad de Android, para que el mensaje de
    /// UMP se vuelva a enseñar como en una instalación nueva. En el Editor y en los tests no hace nada.
    /// </summary>
    public static class UmpConsentReset
    {
        /// <summary>El consentimiento de UMP, borrado (en el hilo principal y antes de <c>ConsentInformation.Update</c>).</summary>
        public static void Reset()
        {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
            try
            {
                GoogleMobileAds.Ump.Api.ConsentInformation.Reset();
            }
            catch (Exception)
            {
                UnityEngine.Debug.LogWarning("[AF.Ads] UMP: no se pudo borrar el consentimiento restaurado");
            }
#endif
        }
    }
}
