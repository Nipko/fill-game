#nullable enable
using System;
using System.IO;
using AF.Platform;
using UnityEngine;

namespace AF.UI
{
    /// <summary>
    /// <see cref="IInstallMarker"/> del teléfono Android (D-072): la marca es el archivo <see cref="MarkerFileName"/> en
    /// <c>Context.getNoBackupFilesDir()</c>, que Android nunca copia (ni la copia automática ni la transferencia entre teléfonos), y el
    /// flag es la clave <see cref="FlagKey"/> de <c>PlayerPrefs</c>, que sí viaja con la copia. Las fechas, de
    /// <c>PackageManager.getPackageInfo</c>. Solo API de la plataforma, sin plugin. Fuera de Android, <see cref="ForPlatform"/> da null.
    /// </summary>
    internal sealed class AndroidInstallMarker : IInstallMarker
    {
        /// <summary>Nombre del archivo de la marca en <c>noBackupFilesDir</c>.</summary>
        public const string MarkerFileName = "af_install_marker";

        /// <summary>Clave de <c>PlayerPrefs</c> del flag (un flag de arranque, 08 §11).</summary>
        public const string FlagKey = "af_install_marked";

        private readonly string _markerPath;

        private AndroidInstallMarker(string markerPath, long firstInstallMs, long lastUpdateMs)
        {
            _markerPath = markerPath;
            FirstInstallMs = firstInstallMs;
            LastUpdateMs = lastUpdateMs;
        }

        /// <summary>La marca de esta plataforma: en un teléfono Android, la de verdad; en el resto (o si falla el JNI), null.</summary>
        public static IInstallMarker? ForPlatform()
        {
            if (Application.platform != RuntimePlatform.Android)
            {
                return null;
            }

            try
            {
                using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using AndroidJavaObject activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                using AndroidJavaObject dir = activity.Call<AndroidJavaObject>("getNoBackupFilesDir");
                string path = dir.Call<string>("getAbsolutePath");
                long first = 0;
                long last = 0;
                try
                {
                    using AndroidJavaObject pm = activity.Call<AndroidJavaObject>("getPackageManager");
                    string package = activity.Call<string>("getPackageName");
                    using AndroidJavaObject info = pm.Call<AndroidJavaObject>("getPackageInfo", package, 0);
                    first = info.Get<long>("firstInstallTime");
                    last = info.Get<long>("lastUpdateTime");
                }
                catch (Exception)
                {
                    // Sin fechas: solo cuentan la marca y el flag (BackupRestorePolicy).
                }

                return string.IsNullOrEmpty(path) ? null : new AndroidInstallMarker(Path.Combine(path, MarkerFileName), first, last);
            }
            catch (Exception)
            {
                Debug.LogWarning("[AF.Backup] no se pudo leer noBackupFilesDir");
                return null;
            }
        }

        /// <inheritdoc />
        public bool Available => true;

        /// <inheritdoc />
        public bool MarkerExists => File.Exists(_markerPath);

        /// <inheritdoc />
        public bool FlagSet => PlayerPrefs.GetInt(FlagKey, 0) == 1;

        /// <inheritdoc />
        public long FirstInstallMs { get; }

        /// <inheritdoc />
        public long LastUpdateMs { get; }

        /// <inheritdoc />
        public void Mark()
        {
            try
            {
                if (!File.Exists(_markerPath))
                {
                    File.WriteAllText(_markerPath, "1");
                }
            }
            catch (Exception)
            {
                Debug.LogWarning("[AF.Backup] no se pudo escribir la marca de instalación");
                return; // sin la marca no se pone el flag: el flag solo vale junto a una marca
            }

            if (!FlagSet)
            {
                PlayerPrefs.SetInt(FlagKey, 1);
                PlayerPrefs.Save();
            }
        }
    }
}
