#nullable enable
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace AF.Tests.EditMode
{
    /// <summary>
    /// 08 §2.3 y D-042: Play Games solo con la sesión silenciosa, sin botón. En el código del juego no hay ninguna llamada al
    /// inicio de sesión interactivo (<c>ManuallyAuthenticate</c>, ni <c>signIn</c> de <c>GamesSignInClient</c> por JNI), y el puerto
    /// real pide la sesión con <c>PlayGamesPlatform.Instance.Authenticate</c>, que en el plugin 2.3.0 es <c>isAuthenticated</c>
    /// (sin interfaz). Guarda de la observación 2 de la prueba de la 1.2.0 (2026-11-30): la hoja «Selecciona un perfil de Play
    /// Games» que salió al abrirse un intersticial en la dev no la pide el juego (<c>docs/dev/play-games.md</c>).
    /// </summary>
    public sealed class PlayGamesSilentOnlyTests
    {
        private static string Scripts => Path.Combine(Application.dataPath, "_Project", "Scripts");

        [Test]
        public void NoGameCode_CallsTheInteractiveSignIn()
        {
            foreach (string file in Directory.GetFiles(Scripts, "*.cs", SearchOption.AllDirectories))
            {
                if (file.Replace('\\', '/').Contains("/Tests/"))
                {
                    continue;
                }

                string src = File.ReadAllText(file);
                Assert.That(src, Does.Not.Contain("ManuallyAuthenticate("), file);
                Assert.That(src, Does.Not.Contain("\"signIn\""), file + ": signIn de GamesSignInClient por JNI");
            }
        }

        [Test]
        public void TheRealPort_AsksOnlyForTheSilentSession()
        {
            string src = File.ReadAllText(Path.Combine(Scripts, "Save", "PlayGames", "PlayGamesSavedGamesPort.cs"));
            Assert.That(src, Does.Contain("PlayGamesPlatform.Instance.Authenticate("));
            int calls = src.Split(new[] { "Authenticate(" }, System.StringSplitOptions.None).Length - 1;
            Assert.That(calls, Is.EqualTo(1), "una sola petición de sesión, la silenciosa");
        }
    }
}
