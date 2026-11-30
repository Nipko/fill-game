#nullable enable
using System;
using AF.Ads.Google;
using AF.Platform;
using AF.Save;
using UnityEngine;

namespace AF.UI
{
    /// <summary>
    /// La copia de seguridad de Android (D-072): el manifiesto la deja encendida (el progreso se conserva al reinstalar o al cambiar de
    /// teléfono), pero la edad declarada y el consentimiento son del dispositivo (08 §7; Q-B12-8 (a), como en <c>CloudMerge</c>). Si
    /// el perfil llegó por la copia a una instalación nueva (<see cref="BackupRestorePolicy"/>), en el arranque en frío se borra
    /// <c>profile.consent</c> y el consentimiento de UMP, y se vuelven a pedir la edad y el consentimiento; el progreso, la cartera y
    /// lo demás se quedan.
    /// </summary>
    public sealed partial class GameBootstrap
    {
        /// <summary>Tests: la marca de instalación (por defecto, la de Android; en el Editor ninguna y nada cambia).</summary>
        internal static IInstallMarker? InstallMarkerOverride { get; set; }

        /// <summary>Tests: sustituye a <see cref="UmpConsentReset.Reset"/>.</summary>
        internal static Action? UmpResetOverride { get; set; }

        /// <summary>Este arranque detectó un perfil restaurado desde la copia de Android y volvió a pedir la edad y el consentimiento.</summary>
        internal bool RestoredFromBackup { get; private set; }

        internal static void ResetBackupRestoreOverrides()
        {
            InstallMarkerOverride = null;
            UmpResetOverride = null;
        }

        /// <summary>
        /// Con el perfil recién leído (arranque en frío, antes de iniciar ningún SDK): si llegó por la copia de Android, sin la edad ni
        /// el consentimiento, y la marca de esta instalación escrita. Con el perfil en solo lectura no se escribe la marca, para
        /// repetirlo en el arranque siguiente.
        /// </summary>
        private void CheckBackupRestore(Profile profile, IProfileStore store, bool firstRun, bool locked)
        {
            if (_capture.Active)
            {
                return; // D-066 E1: la toma no toca el perfil del teléfono
            }

            IInstallMarker? marker = InstallMarkerOverride;
            if (marker == null && LaunchOptions.ProfileStoreOverride == null && LaunchOptions.ProfileDirectoryOverride == null)
            {
                marker = AndroidInstallMarker.ForPlatform();
            }

            if (marker == null || !marker.Available)
            {
                return;
            }

            if (BackupRestorePolicy.IsRestored(marker))
            {
                if (UmpResetOverride != null)
                {
                    UmpResetOverride();
                }
                else
                {
                    UmpConsentReset.Reset();
                }

                if (!firstRun)
                {
                    RestoredFromBackup = true;
                    Debug.Log("[AF.Backup] perfil restaurado desde la copia de Android: se vuelven a pedir la edad y el consentimiento");
                }

                if (profile.Consent != null)
                {
                    profile.Consent = null;
                    if (locked || !store.TrySave(profile))
                    {
                        return; // sin guardar, la marca tampoco: el arranque siguiente lo repite
                    }
                }
            }

            if (!locked)
            {
                marker.Mark();
            }
        }
    }
}
