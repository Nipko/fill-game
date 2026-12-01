#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using System.Xml;
using AF.EditorTools;
using NUnit.Framework;
using UnityEngine;

namespace AF.Tests.EditMode
{
    /// <summary>
    /// D-072 y su añadido del 2026-11-30: la copia de seguridad de Android sigue encendida con una lista blanca (el tope de 25 MB
    /// de la copia automática). El plugin <c>AfBackupRules.androidlib</c> solo trae el manifiesto (sin código, dependencias ni
    /// permisos, y sin el <c>applicationId</c>); <see cref="AndroidBackupRules"/> genera en cada build los dos XML con solo el perfil
    /// y el archivo de PlayerPrefs del <c>applicationId</c> del build.
    /// </summary>
    public sealed class AfBackupRulesPluginTests
    {
        private const string DevId = "com.amazonfill.dev";

        // Un id cualquiera con la forma del de release (el real no va en el repositorio: regla 6).
        private const string OtherId = "com.estudio.juego";

        private static string PluginDir => Path.Combine(Application.dataPath, "_Project", "Plugins", "Android", "AfBackupRules.androidlib");

        // Sin los comentarios XML, que explican las reglas con las mismas palabras que se buscan.
        private static string Read(params string[] parts) =>
            Regex.Replace(File.ReadAllText(Path.Combine(PluginDir, Path.Combine(parts))).Replace("\r\n", "\n"), "<!--.*?-->", string.Empty, RegexOptions.Singleline);

        [Test]
        public void Plugin_IsManifestOnly_WithoutCodeRulesOrPermissions()
        {
            Assert.That(Directory.Exists(PluginDir), Is.True, "sin el plugin, la copia vuelve a llevarlo todo y supera los 25 MB");
            Assert.That(Directory.GetFiles(PluginDir, "*.java", SearchOption.AllDirectories), Is.Empty, "sin código");
            Assert.That(Directory.GetFiles(PluginDir, "*.kt", SearchOption.AllDirectories), Is.Empty, "sin código");
            Assert.That(Directory.GetFiles(PluginDir, "*.xml", SearchOption.AllDirectories), Has.Length.EqualTo(1),
                "solo el manifiesto: las reglas llevan el applicationId y se generan en el build (regla 6)");
            string gradle = Read("build.gradle");
            Assert.That(gradle, Does.Contain("namespace 'com.amazonfill.backuprules'"), "AGP 9: namespace en cada .androidlib");
            Assert.That(gradle, Does.Contain("minSdk 26"));
            Assert.That(gradle, Does.Not.Contain("dependencies"), "regla 4: nada de dependencias nuevas");

            string manifest = Read("src", "main", "AndroidManifest.xml");
            Assert.That(manifest, Does.Not.Contain("uses-permission"));
            Assert.That(manifest, Does.Not.Contain("allowBackup"), "la copia sigue encendida: el progreso viaja");
            Assert.That(manifest, Does.Contain("android:dataExtractionRules=\"@xml/af_data_extraction_rules\""), "Android 12+");
            Assert.That(manifest, Does.Contain("android:fullBackupContent=\"@xml/af_backup_rules\""), "Android 8-11");
            Assert.That(manifest, Does.Not.Contain("amazonfill.dev").And.Not.Contain("tintalu"), "regla 6: ningún applicationId");
        }

        [TestCase(DevId)]
        [TestCase(OtherId)]
        public void FullBackupContent_IncludesOnlyTheProfileAndPlayerPrefs(string id)
        {
            XmlElement root = Parse(AndroidBackupRules.FullBackupContent(id));
            Assert.That(root.Name, Is.EqualTo("full-backup-content"));
            Assert.That(Rules(root), Is.EquivalentTo(Expected(id)));
        }

        [TestCase(DevId)]
        [TestCase(OtherId)]
        public void DataExtractionRules_IncludeOnlyTheProfileAndPlayerPrefs_InTheCloudAndBetweenPhones(string id)
        {
            XmlElement root = Parse(AndroidBackupRules.DataExtractionRules(id));
            Assert.That(root.Name, Is.EqualTo("data-extraction-rules"));
            var sections = new List<string>();
            foreach (XmlNode node in root.ChildNodes)
            {
                if (node is XmlElement section)
                {
                    sections.Add(section.Name);
                    Assert.That(Rules(section), Is.EquivalentTo(Expected(id)), section.Name);
                }
            }

            Assert.That(sections, Is.EqualTo(new[] { "cloud-backup", "device-transfer" }));
        }

        [Test]
        public void PlayerPrefsFile_IsUnitysV2Name_AndCarriesTheBuildsId()
        {
            Assert.That(AndroidBackupRules.PlayerPrefsFile(DevId), Is.EqualTo("com.amazonfill.dev.v2.playerprefs.xml"));
            Assert.That(AndroidBackupRules.DataExtractionRules(OtherId), Does.Contain("com.estudio.juego.v2.playerprefs.xml")
                .And.Not.Contain(DevId), "el id del build, no el de prueba");
        }

        [TestCase("")]
        [TestCase("sinpunto")]
        [TestCase("com.x\" /><include domain=\"root\" path=\".")]
        [TestCase("com.1x")]
        public void InvalidApplicationId_Throws(string id)
        {
            Assert.That(() => AndroidBackupRules.FullBackupContent(id), Throws.TypeOf<ArgumentException>());
            Assert.That(() => AndroidBackupRules.DataExtractionRules(id), Throws.TypeOf<ArgumentException>());
        }

        [Test]
        public void WriteTo_WritesBothRulesIntoThePluginCopy_AndFailsWithoutIt()
        {
            string root = Path.Combine(Path.GetTempPath(), "af-backup-rules-" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(root);
                Assert.That(() => AndroidBackupRules.WriteTo(root, DevId), Throws.TypeOf<DirectoryNotFoundException>(),
                    "sin el plugin en el proyecto Gradle no hay manifiesto que use las reglas");

                Directory.CreateDirectory(Path.Combine(root, AndroidBackupRules.PluginFolder));
                string dir = AndroidBackupRules.WriteTo(root, DevId);
                Assert.That(dir, Is.EqualTo(Path.Combine(root, AndroidBackupRules.PluginFolder, "src", "main", "res", "xml")));
                Assert.That(File.ReadAllText(Path.Combine(dir, "af_backup_rules.xml")), Is.EqualTo(AndroidBackupRules.FullBackupContent(DevId)));
                Assert.That(File.ReadAllText(Path.Combine(dir, "af_data_extraction_rules.xml")), Is.EqualTo(AndroidBackupRules.DataExtractionRules(DevId)));
            }
            finally
            {
                if (Directory.Exists(root))
                {
                    Directory.Delete(root, true);
                }
            }
        }

        [Test]
        public void ApplicationIdFromGradle_ReadsTheLauncherLine()
        {
            Assert.That(AndroidBackupRules.ApplicationIdFromGradle("android {\n    defaultConfig {\n        applicationId \"com.amazonfill.dev\"\n"), Is.EqualTo(DevId));
            Assert.That(AndroidBackupRules.ApplicationIdFromGradle("applicationId 'com.estudio.juego'"), Is.EqualTo(OtherId));
            Assert.That(AndroidBackupRules.ApplicationIdFromGradle("android { }"), Is.Null);
        }

        private static string[] Expected(string id) => new[]
        {
            "include external profile.json",
            "include external profile.bak",
            "include file profile.json",
            "include file profile.bak",
            "include sharedpref " + id + ".v2.playerprefs.xml",
        };

        private static XmlElement Parse(string xml)
        {
            var doc = new XmlDocument();
            doc.LoadXml(xml);
            return doc.DocumentElement!;
        }

        // Cada regla hija como "elemento dominio ruta" (un <exclude> también saldría, y el test fallaría).
        private static List<string> Rules(XmlElement parent)
        {
            var rules = new List<string>();
            foreach (XmlNode node in parent.ChildNodes)
            {
                if (node is XmlElement e)
                {
                    rules.Add(e.Name + " " + e.GetAttribute("domain") + " " + e.GetAttribute("path"));
                }
            }

            return rules;
        }
    }
}
