#nullable enable
using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
#if UNITY_ANDROID
using UnityEditor;
using UnityEditor.Android;
using UnityEditor.Build;
#endif

namespace AF.EditorTools
{
    /// <summary>
    /// Reglas de la copia de seguridad de Android como lista blanca (D-072 y su añadido del 2026-11-30: el tope de 25 MB de la
    /// copia automática). Solo viajan el perfil (<c>profile.json</c> y su copia <c>profile.bak</c>, en
    /// <c>Application.persistentDataPath</c>: <c>getExternalFilesDir</c> en los teléfonos y, si no la hay, <c>getFilesDir</c>) y el
    /// archivo de <c>PlayerPrefs</c> de Unity (<c>&lt;applicationId&gt;.v2.playerprefs.xml</c>, con el flag
    /// <c>af_install_marked</c>). Nada más: ni las cachés de los anuncios, de WebView y de los SDK (82,5 MB en la 1.2.1 de Play,
    /// observación 1 de la prueba del 2026-11-30), ni los ajustes de Firebase, ni el consentimiento de UMP, ni la marca de
    /// <c>noBackupFilesDir</c>.
    /// <para>
    /// El nombre de PlayerPrefs lleva el <c>applicationId</c>, que no puede estar en el repositorio (regla 6 de CLAUDE.md): los
    /// dos XML se generan en cada build desde el del build (<c>PlayerSettings</c>, el mismo que escribe Unity en
    /// <c>launcher/build.gradle</c>) y se escriben en la copia de <c>AfBackupRules.androidlib</c> del proyecto Gradle exportado. El
    /// plugin del repositorio solo trae el manifiesto que los referencia: si este paso no corre, el build falla al enlazar los
    /// recursos en lugar de salir sin reglas. Las funciones de texto son puras para probarlas en EditMode
    /// (<c>AfBackupRulesPluginTests</c>).
    /// </para>
    /// </summary>
    public static class AndroidBackupRules
    {
        /// <summary>Carpeta del plugin dentro de <c>unityLibrary</c> en el proyecto Gradle exportado.</summary>
        public const string PluginFolder = "AfBackupRules.androidlib";

        /// <summary>Reglas de Android 8-11 (<c>android:fullBackupContent</c>).</summary>
        public const string FullBackupFile = "af_backup_rules.xml";

        /// <summary>Reglas de Android 12+ (<c>android:dataExtractionRules</c>).</summary>
        public const string DataExtractionFile = "af_data_extraction_rules.xml";

        /// <summary>Archivos del perfil que viajan (<c>AF.Save.LocalProfileStore.FileName</c> y <c>BackupFileName</c>).</summary>
        public static readonly string[] ProfileFiles = { "profile.json", "profile.bak" };

        /// <summary>
        /// Dominios del perfil: <c>external</c> es <c>getExternalFilesDir</c>, donde Unity pone <c>persistentDataPath</c> en los
        /// teléfonos; <c>file</c> es <c>getFilesDir</c>, el respaldo de Unity si no hay almacenamiento externo.
        /// </summary>
        public static readonly string[] ProfileDomains = { "external", "file" };

        // Un applicationId de Android: segmentos de letra inicial y letras, cifras o '_', separados por puntos (al menos dos).
        private static readonly Regex ApplicationIdPattern = new Regex("^[A-Za-z][A-Za-z0-9_]*(\\.[A-Za-z][A-Za-z0-9_]*)+$");

        /// <summary>El archivo de <c>PlayerPrefs</c> de Unity en Android (<c>shared_prefs/&lt;applicationId&gt;.v2.playerprefs.xml</c>).</summary>
        public static string PlayerPrefsFile(string applicationId) => CheckedId(applicationId) + ".v2.playerprefs.xml";

        /// <summary>Las reglas de Android 8-11: un <c>&lt;full-backup-content&gt;</c> con solo los <c>&lt;include&gt;</c> del juego.</summary>
        public static string FullBackupContent(string applicationId)
        {
            var sb = new StringBuilder();
            Header(sb, "Android 8-11 (android:fullBackupContent)");
            sb.Append("<full-backup-content>\n");
            Includes(sb, applicationId, "    ");
            sb.Append("</full-backup-content>\n");
            return sb.ToString();
        }

        /// <summary>Las reglas de Android 12+: los mismos <c>&lt;include&gt;</c> en la nube y en la transferencia entre teléfonos.</summary>
        public static string DataExtractionRules(string applicationId)
        {
            var sb = new StringBuilder();
            Header(sb, "Android 12+ (android:dataExtractionRules), en la nube y entre telefonos");
            sb.Append("<data-extraction-rules>\n");
            foreach (string section in new[] { "cloud-backup", "device-transfer" })
            {
                sb.Append("    <").Append(section).Append(">\n");
                Includes(sb, applicationId, "        ");
                sb.Append("    </").Append(section).Append(">\n");
            }

            sb.Append("</data-extraction-rules>\n");
            return sb.ToString();
        }

        /// <summary>
        /// Escribe los dos XML en <c>&lt;unityLibrary&gt;/AfBackupRules.androidlib/src/main/res/xml/</c> y devuelve la carpeta.
        /// </summary>
        /// <exception cref="DirectoryNotFoundException">El proyecto exportado no lleva el plugin.</exception>
        public static string WriteTo(string unityLibraryPath, string applicationId)
        {
            string plugin = Path.Combine(unityLibraryPath, PluginFolder);
            if (!Directory.Exists(plugin))
            {
                throw new DirectoryNotFoundException("el proyecto Gradle no lleva " + PluginFolder + " (" + plugin + ")");
            }

            string dir = Path.Combine(plugin, "src", "main", "res", "xml");
            Directory.CreateDirectory(dir);
            var utf8 = new UTF8Encoding(false);
            File.WriteAllText(Path.Combine(dir, FullBackupFile), FullBackupContent(applicationId), utf8);
            File.WriteAllText(Path.Combine(dir, DataExtractionFile), DataExtractionRules(applicationId), utf8);
            return dir;
        }

        /// <summary>
        /// El <c>applicationId</c> de <c>launcher/build.gradle</c> (<c>applicationId "x"</c> o <c>'x'</c>), o null si no está.
        /// </summary>
        public static string? ApplicationIdFromGradle(string gradleText)
        {
            Match m = Regex.Match(gradleText ?? string.Empty, "applicationId\\s+[\"']([^\"']+)[\"']");
            return m.Success ? m.Groups[1].Value : null;
        }

        private static string CheckedId(string applicationId)
        {
            if (applicationId == null || !ApplicationIdPattern.IsMatch(applicationId))
            {
                throw new ArgumentException("applicationId no valido para las reglas de la copia: '" + applicationId + "'", nameof(applicationId));
            }

            return applicationId;
        }

        private static void Header(StringBuilder sb, string what)
        {
            sb.Append("<?xml version=\"1.0\" encoding=\"utf-8\"?>\n");
            sb.Append("<!-- D-072 (lista blanca por el tope de 25 MB), ").Append(what)
              .Append(". Generado en cada build por AF.EditorTools.AndroidBackupRules: no lo edites. Solo viajan el perfil y PlayerPrefs. -->\n");
        }

        private static void Includes(StringBuilder sb, string applicationId, string indent)
        {
            string prefs = PlayerPrefsFile(applicationId);
            foreach (string domain in ProfileDomains)
            {
                foreach (string file in ProfileFiles)
                {
                    sb.Append(indent).Append("<include domain=\"").Append(domain).Append("\" path=\"").Append(file).Append("\" />\n");
                }
            }

            sb.Append(indent).Append("<include domain=\"sharedpref\" path=\"").Append(prefs).Append("\" />\n");
        }
    }

#if UNITY_ANDROID
    /// <summary>Gancho del build de Android: genera las reglas de la copia tras exportar el proyecto Gradle (<see cref="AndroidBackupRules"/>).</summary>
    internal sealed class AndroidBackupRulesGradleHook : IPostGenerateGradleAndroidProject
    {
        private const string LogPrefix = "[AF.BackupRules] ";

        /// <inheritdoc />
        public int callbackOrder => 0;

        /// <inheritdoc />
        public void OnPostGenerateGradleAndroidProject(string path)
        {
            string id = PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android);
            string launcher = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path)) ?? path, "launcher", "build.gradle");
            if (File.Exists(launcher))
            {
                string? gradleId = AndroidBackupRules.ApplicationIdFromGradle(File.ReadAllText(launcher));
                if (gradleId != null && !string.Equals(gradleId, id, StringComparison.Ordinal))
                {
                    throw new BuildFailedException(LogPrefix + "applicationId distinto en PlayerSettings y en launcher/build.gradle: las reglas de la copia no sabrian que PlayerPrefs llevar (D-072).");
                }
            }

            try
            {
                AndroidBackupRules.WriteTo(path, id);
            }
            catch (Exception e) when (e is ArgumentException || e is IOException)
            {
                throw new BuildFailedException(LogPrefix + "no se pudieron generar las reglas de la copia (D-072): " + e.Message);
            }

            UnityEngine.Debug.Log(LogPrefix + "reglas de la copia generadas (lista blanca: perfil y PlayerPrefs; D-072).");
        }
    }
#endif
}
