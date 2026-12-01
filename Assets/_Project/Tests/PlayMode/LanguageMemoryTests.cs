#nullable enable
using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using AF.GameFlow;
using AF.Localization;
using AF.Save;
using AF.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.TestTools;

namespace AF.Tests.PlayMode
{
    /// <summary>
    /// Observación 8 de la prueba del 2026-11-30 (1.2): el montón de Mono subía de 68 a 116 MiB tras cambiar dos veces de idioma.
    /// Cada cambio recarga la escena (<c>RebuildUi</c>): aquí se cambia de idioma seis veces y se comprueba que las escenas
    /// anteriores no quedan vivas (ningún <c>GameBootstrap</c> ni inicio viejo alcanzable tras un GC completo), que no se acumulan
    /// objetos de Unity y que el montón gestionado, tras recoger la basura, no crece de una vuelta a otra. No es una fuga: lo que
    /// subía es el reservado de IL2CPP, que no baja, por el pico de construir la escena nueva con la vieja aún sin recoger; por eso
    /// la reconstrucción hace un GC completo antes de construir (<c>GameBootstrap.CollectBeforeRebuild</c>).
    /// <para>
    /// Observación 3 de la prueba de la 1.2.1: en el teléfono sí era una fuga (+16 MiB por cambio, sin tope en 10 cambios): el
    /// plugin de Google guardaba en Java el proveedor de anuncios de cada escena, y con él la escena entera. En el editor los anuncios
    /// son simulados; lo cubre <c>GoogleConsentBootTests.ChangingLanguage_ReleasesTheAdsOfThePreviousScene</c>. Aquí, además, la
    /// cuenta de escenas viejas vivas de la sonda (<c>GameBootstrap.OldScenesAlive</c>), las texturas y el Mono usado tras el GC.
    /// </para>
    /// </summary>
    public sealed class LanguageMemoryTests
    {
        private static readonly string[] Languages = { "en", "pt-BR", "es-419", "en", "pt-BR", "es-419" };

        [TearDown]
        public void TearDown()
        {
            LaunchOptions.Reset();
            LocSetUpFixture.ConfigureEs419();
        }

        [UnityTest]
        public IEnumerator ChangingLanguage_DoesNotKeepThePreviousScenes_NorGrowTheHeap()
        {
            var store = new MemoryProfileStore(SettingsScreenTests.ProfileAt(4));
            yield return PlayModeHelpers.LoadApp(store);

            var olds = new List<WeakReference>();
            var heap = new List<long>();
            var objects = new List<int>();
            var textures = new List<int>();
            var monoUsed = new List<long>();
            int oldAliveMax = 0;
            int collections = GameBootstrap.RebuildCollections;
            for (int i = 0; i < Languages.Length; i++)
            {
                Track(olds);
                int before = GameBootstrap.Current!.GetInstanceID();
                Assert.That(GameBootstrap.Current.ChooseLanguage(Languages[i]), Is.True, Languages[i]);
                yield return PlayModeHelpers.WaitFor(
                    () => GameBootstrap.Current != null && GameBootstrap.Current.GetInstanceID() != before
                        && GameBootstrap.Current.App != null && GameBootstrap.Current.App.Screen != AppScreen.Boot,
                    "reconstrucción en " + Languages[i]);
                Assert.That(Loc.Locale, Is.EqualTo(Languages[i]));
                yield return null;
                yield return null;
                yield return Resources.UnloadUnusedAssets();
                heap.Add(CollectedHeap());
                monoUsed.Add(Profiler.GetMonoUsedSizeLong());
                objects.Add(UnityEngine.Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length);
                textures.Add(Resources.FindObjectsOfTypeAll<Texture2D>().Length);
                oldAliveMax = Math.Max(oldAliveMax, GameBootstrap.OldScenesAlive);
            }

            int alive = 0;
            foreach (WeakReference w in olds)
            {
                if (w.IsAlive)
                {
                    alive++;
                }
            }

            string trace = "montón tras GC (MiB): " + string.Join(", ", heap.ConvertAll(b => (b / 1048576.0).ToString("0.0")))
                + "; GameObjects: " + string.Join(", ", objects) + "; Texture2D: " + string.Join(", ", textures)
                + "; Mono usado (MiB): " + string.Join(", ", monoUsed.ConvertAll(b => (b / 1048576.0).ToString("0.0")))
                + "; escenas viejas vivas (sonda): " + oldAliveMax;
            Debug.Log("[AF.Test] " + trace);
            Assert.That(GameBootstrap.RebuildCollections - collections, Is.EqualTo(Languages.Length), "cada reconstrucción recoge la escena anterior antes de construir");
            // Márgenes contra los falsos positivos: el GC de Mono es conservador (un puntero suelto en la pila puede retener un
            // objeto) y alguna corrutina o efecto puede estar a medias al contar. Una fuga real retiene las seis escenas (12
            // referencias), suma cientos de GameObjects y crece el montón en cada vuelta.
            Assert.That(alive, Is.LessThanOrEqualTo(2), "escenas viejas todavía alcanzables: algo estático las retiene. " + trace);
            Assert.That(Math.Abs(objects[objects.Count - 1] - objects[1]), Is.LessThanOrEqualTo(Math.Max(20, objects[1] / 50)),
                "los GameObjects no se acumulan (±2 %). " + trace);
            Assert.That(oldAliveMax, Is.LessThanOrEqualTo(1), "la sonda de la reconstrucción no ve escenas viejas vivas tras su GC. " + trace);
            Assert.That(Math.Abs(textures[textures.Count - 1] - textures[1]), Is.LessThanOrEqualTo(Math.Max(10, textures[1] / 50)),
                "las texturas del arte por código no se acumulan (±2 %). " + trace);
            Assert.That(monoUsed[monoUsed.Count - 1] - monoUsed[2], Is.LessThan(16L * 1048576L), "el Mono usado tras el GC no crece por vuelta. " + trace);
            // De la tercera vuelta a la sexta (las cachés de los tres idiomas ya hechas), sin crecer más de 16 MiB (4 por vuelta).
            Assert.That(heap[heap.Count - 1] - heap[2], Is.LessThan(16L * 1048576L), "el montón gestionado no crece por vuelta. " + trace);
        }

        // Fuera del iterador y sin inlining: ninguna referencia fuerte se queda en una variable del iterador ni en la pila.
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void Track(List<WeakReference> olds)
        {
            GameBootstrap boot = GameBootstrap.Current!;
            olds.Add(new WeakReference(boot));
            if (boot.Lobby != null)
            {
                olds.Add(new WeakReference(boot.Lobby));
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static long CollectedHeap()
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            return GC.GetTotalMemory(true);
        }
    }
}
