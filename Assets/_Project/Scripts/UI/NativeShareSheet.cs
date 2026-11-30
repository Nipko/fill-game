#nullable enable
using System;
using System.Runtime.InteropServices;
using AF.Platform;
using UnityEngine;

namespace AF.UI
{
    /// <summary>
    /// Hoja nativa de compartir texto plano (D-070; T4), sin SDK ni permisos:
    /// <list type="bullet">
    /// <item>Android: <c>Intent.ACTION_SEND</c> (<c>text/plain</c>) + <c>Intent.createChooser</c> por JNI, como <see cref="AndroidAppSettings"/>.</item>
    /// <item>iOS: <c>UIActivityViewController</c> en <c>Plugins/iOS/AfPlatform.mm</c> (<c>AfShareText</c>).</item>
    /// <item>Editor / escritorio: no hace nada y devuelve false.</item>
    /// </list>
    /// </summary>
    public sealed class NativeShareSheet : IShareSheet
    {
        private const string LogPrefix = "[AF.NativeShareSheet] ";

        /// <summary>Instancia compartida.</summary>
        public static readonly NativeShareSheet Instance = new NativeShareSheet();

        private NativeShareSheet()
        {
        }

#if UNITY_IOS && !UNITY_EDITOR
        // El bool de C++ (AfPlatform.mm) ocupa 1 byte: sin U1, el bool de C# se lee como BOOL de Win32 (4 bytes) y el valor de
        // vuelta puede salir con basura de los bytes altos.
        [DllImport("__Internal")]
        [return: MarshalAs(UnmanagedType.U1)]
        private static extern bool AfShareText(string utf8Text);
#endif

        /// <inheritdoc />
        public bool ShareText(string text, string chooserTitle)
        {
            if (string.IsNullOrEmpty(text))
            {
                return false;
            }

            if (Application.platform == RuntimePlatform.IPhonePlayer)
            {
#if UNITY_IOS && !UNITY_EDITOR
                try
                {
                    return AfShareText(text);
                }
                catch (Exception e)
                {
                    Debug.LogWarning(LogPrefix + "no se pudo abrir la hoja de compartir en iOS: " + e.Message);
                    return false;
                }
#else
                return false;
#endif
            }

            if (Application.platform != RuntimePlatform.Android)
            {
                return false;
            }

#if UNITY_ANDROID
            try
            {
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (AndroidJavaObject? activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                {
                    if (activity == null)
                    {
                        return false;
                    }

                    using (var intentClass = new AndroidJavaClass("android.content.Intent"))
                    using (var sendIntent = new AndroidJavaObject("android.content.Intent", "android.intent.action.SEND"))
                    {
                        sendIntent.Call<AndroidJavaObject>("setType", "text/plain").Dispose();
                        sendIntent.Call<AndroidJavaObject>("putExtra", "android.intent.extra.TEXT", text).Dispose();
                        using (AndroidJavaObject chooser = intentClass.CallStatic<AndroidJavaObject>("createChooser", sendIntent, chooserTitle ?? string.Empty))
                        {
                            activity.Call("startActivity", chooser);
                            return true;
                        }
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning(LogPrefix + "no se pudo abrir la hoja de compartir en Android: " + e.Message);
                return false;
            }
#else
            return false;
#endif
        }
    }
}
