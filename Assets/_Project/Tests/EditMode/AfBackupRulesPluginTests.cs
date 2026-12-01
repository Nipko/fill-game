#nullable enable
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

namespace AF.Tests.EditMode
{
    /// <summary>
    /// D-072: el plugin <c>AfBackupRules.androidlib</c> deja encendida la copia de seguridad de Android (el perfil y PlayerPrefs
    /// viajan, con el flag <c>af_install_marked</c>) y solo excluye los ajustes de Firebase que guardan si la analítica y Crashlytics
    /// recogen. Solo recursos y manifiesto: sin código, dependencias ni permisos, y sin el <c>applicationId</c> en ninguna regla.
    /// </summary>
    public sealed class AfBackupRulesPluginTests
    {
        private static readonly string[] Excluded = { "com.google.android.gms.measurement.prefs.xml", "com.google.firebase.crashlytics.xml" };

        private static string PluginDir => Path.Combine(Application.dataPath, "_Project", "Plugins", "Android", "AfBackupRules.androidlib");

        // Sin los comentarios XML, que explican las reglas con las mismas palabras que se buscan.
        private static string Read(params string[] parts) =>
            Regex.Replace(File.ReadAllText(Path.Combine(PluginDir, Path.Combine(parts))).Replace("\r\n", "\n"), "<!--.*?-->", string.Empty, RegexOptions.Singleline);

        [Test]
        public void Plugin_IsResourcesOnly_WithoutCodeOrPermissions()
        {
            Assert.That(Directory.Exists(PluginDir), Is.True, "sin el plugin, los ajustes de Firebase vuelven con la copia");
            Assert.That(Directory.GetFiles(PluginDir, "*.java", SearchOption.AllDirectories), Is.Empty, "sin código");
            Assert.That(Directory.GetFiles(PluginDir, "*.kt", SearchOption.AllDirectories), Is.Empty, "sin código");
            string gradle = Read("build.gradle");
            Assert.That(gradle, Does.Contain("namespace 'com.amazonfill.backuprules'"), "AGP 9: namespace en cada .androidlib");
            Assert.That(gradle, Does.Contain("minSdk 26"));
            Assert.That(gradle, Does.Not.Contain("dependencies"), "regla 4: nada de dependencias nuevas");

            string manifest = Read("src", "main", "AndroidManifest.xml");
            Assert.That(manifest, Does.Not.Contain("uses-permission"));
            Assert.That(manifest, Does.Not.Contain("allowBackup"), "la copia sigue encendida: el progreso viaja");
            Assert.That(manifest, Does.Contain("android:dataExtractionRules=\"@xml/af_data_extraction_rules\""), "Android 12+");
            Assert.That(manifest, Does.Contain("android:fullBackupContent=\"@xml/af_backup_rules\""), "Android 8-11");
        }

        [Test]
        public void Rules_OnlyExcludeTheFirebaseSettings_AndKeepEverythingElse()
        {
            string full = Read("src", "main", "res", "xml", "af_backup_rules.xml");
            string data = Read("src", "main", "res", "xml", "af_data_extraction_rules.xml");
            foreach (string rules in new[] { full, data })
            {
                Assert.That(rules, Does.Not.Contain("<include"), "con un <include>, Android dejaría de copiar todo lo demás (el perfil)");
                Assert.That(rules, Does.Not.Contain("playerprefs"), "PlayerPrefs viaja: lleva el flag af_install_marked");
                Assert.That(rules, Does.Not.Contain("amazonfill").And.Not.Contain("tintalu"), "regla 6: ningún applicationId");
                foreach (Match m in Regex.Matches(rules, "<exclude domain=\"(\\w+)\" path=\"([^\"]+)\""))
                {
                    Assert.That(m.Groups[1].Value, Is.EqualTo("sharedpref"));
                    Assert.That(Excluded, Does.Contain(m.Groups[2].Value));
                }
            }

            Assert.That(Regex.Matches(full, "<exclude ").Count, Is.EqualTo(Excluded.Length));
            Assert.That(data, Does.Contain("<cloud-backup>").And.Contain("<device-transfer>"));
            Assert.That(Regex.Matches(data, "<exclude ").Count, Is.EqualTo(2 * Excluded.Length), "en la nube y entre teléfonos");
        }
    }
}
