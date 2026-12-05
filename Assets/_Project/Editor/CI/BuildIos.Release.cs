#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace AF.EditorTools
{
    /// <summary>
    /// Export de release de iOS para TestFlight y la App Store (fase M5a de <c>docs/dev/traspaso/mac-testflight.md</c>, D-067): el
    /// proyecto de Xcode sin Development Build, con la identidad de release, en <see cref="XcodeReleaseDir"/>. Xcode lo archiva, lo firma
    /// con el equipo de Parallext y lo sube (<c>scripts/ios-testflight.sh</c>); publica el dueño.
    ///
    /// Uso en la Mac, en batchmode (sin ningún Editor abierto en la carpeta):
    ///   Unity -batchmode -nographics -quit -buildTarget iOS -projectPath . -logFile Logs/build-ios-release.log
    ///         -executeMethod AF.EditorTools.BuildIos.ExportXcodeRelease -afVersionName 1.2.2 -afBuildNumber 1
    ///   con <c>-afApplicationId &lt;id&gt;</c> o la variable <c>AF_RELEASE_APPLICATION_ID</c> (como <see cref="BuildRelease"/> en Android;
    ///   regla dura 6: el ID definitivo nunca se escribe en el código). <c>-afRehearsal</c> exporta la misma configuración de release
    ///   con la identidad de prueba (<c>com.amazonfill.dev</c>), para instalarla por cable; nunca se sube.
    ///
    /// Códigos de salida (solo en batchmode): los de <see cref="ExportXcode"/> (0, 2, 3, 4 y 5) y
    ///   6  argumentos inválidos (sin <c>-afVersionName</c> o <c>-afBuildNumber</c>, o con un formato que no vale)
    ///   7  identidad inválida (sin ID ni <c>-afRehearsal</c>, el ID provisional en un release, o ID con <c>-afRehearsal</c>)
    /// </summary>
    public static partial class BuildIos
    {
        /// <summary>El proyecto de Xcode de release (aparte del de desarrollo, para no mezclar firmas ni Pods).</summary>
        public const string XcodeReleaseDir = OutputDir + "/XcodeRelease";

        /// <summary>Proyecto de Firebase de prod (D-035, añadido del 2026-10-27; identificador público).</summary>
        public const string ProdFirebaseProjectId = "tintalu";

        /// <summary>
        /// Entitlement de App Attest (App Check en release, <c>FirebaseBoot</c>): el entorno de producción, que también vale en TestFlight.
        /// </summary>
        public const string AppAttestEntitlement = "com.apple.developer.devicecheck.appattest-environment";

        /// <summary>El archivo de entitlements que este export añade al objetivo de la app.</summary>
        public const string ReleaseEntitlementsPath = "Unity-iPhone/Tintalu.entitlements";

        /// <summary>
        /// Manifiesto de privacidad de la app (las <i>required reason APIs</i> del código propio; los SDK y UnityFramework traen el suyo).
        /// Vive en una carpeta <c>Editor</c>: no entra en el juego, solo lo copia el post-proceso.
        /// </summary>
        public const string PrivacyManifestSource = "Assets/_Project/Editor/CI/Ios/PrivacyInfo.xcprivacy";

        private const int ExitArgs = 6;
        private const int ExitIdentity = 7;

        // Mientras ExportXcodeRelease construye (lo mira el post-proceso); null en el export de desarrollo.
        private static IosReleaseOptions? s_release;

        /// <summary>Opciones del export de release.</summary>
        public sealed class IosReleaseOptions
        {
            /// <summary>Bundle ID de release (de <c>-afApplicationId</c> o <c>AF_RELEASE_APPLICATION_ID</c>); null en el ensayo.</summary>
            public string? ApplicationId;

            /// <summary>Ensayo: la configuración de release con la identidad de prueba.</summary>
            public bool Rehearsal;

            /// <summary><c>CFBundleShortVersionString</c>, la versión visible (la de Android).</summary>
            public string? VersionName;

            /// <summary><c>CFBundleVersion</c>: crece en cada subida a App Store Connect.</summary>
            public int BuildNumber;

            /// <summary>El bundle ID que lleva el build.</summary>
            public string EffectiveId => Rehearsal ? ProjectSetup.ApplicationId : ApplicationId ?? string.Empty;
        }

        [MenuItem("Amazon Fill/CI/Exportar el proyecto de Xcode (release)")]
        public static void ExportXcodeRelease()
        {
            int code;
            try
            {
                string? error = ParseReleaseArgs(Environment.GetCommandLineArgs(),
                    Environment.GetEnvironmentVariable(BuildRelease.ApplicationIdEnv), out IosReleaseOptions? options);
                if (error != null)
                {
                    Debug.LogError(LogPrefix + error + ".");
                    code = error.StartsWith("identidad", StringComparison.Ordinal) ? ExitIdentity : ExitArgs;
                }
                else
                {
                    code = RunRelease(options!);
                }
            }
            catch (Exception e)
            {
                Debug.LogError(LogPrefix + "excepción: " + e);
                code = ExitBuildFailed;
            }

            if (code == ExitOk)
            {
                Debug.Log(LogPrefix + "OK: " + XcodeReleaseDir);
            }
            else
            {
                Debug.LogError(LogPrefix + "FALLO (código " + code + ").");
            }

            if (Application.isBatchMode)
            {
                EditorApplication.Exit(code);
            }
        }

        /// <summary>
        /// Lee <c>-afApplicationId &lt;id&gt;</c>, <c>-afRehearsal</c>, <c>-afVersionName &lt;M.m.p&gt;</c> y <c>-afBuildNumber &lt;n&gt;</c>;
        /// el ID de <paramref name="envApplicationId"/> solo se usa sin <c>-afApplicationId</c> y fuera del ensayo. Devuelve el error
        /// (los de identidad empiezan por «identidad»), o null.
        /// </summary>
        public static string? ParseReleaseArgs(string[] args, string? envApplicationId, out IosReleaseOptions? options)
        {
            options = null;
            var o = new IosReleaseOptions();
            bool idFromArgs = false;
            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i];
                if (a == "-afRehearsal")
                {
                    o.Rehearsal = true;
                }
                else if (a == "-afApplicationId" || a == "-afVersionName" || a == "-afBuildNumber")
                {
                    if (i + 1 >= args.Length || args[i + 1].StartsWith("-", StringComparison.Ordinal))
                    {
                        return a + " sin valor";
                    }

                    string value = args[++i];
                    if (a == "-afApplicationId")
                    {
                        o.ApplicationId = value.Trim();
                        idFromArgs = true;
                    }
                    else if (a == "-afVersionName")
                    {
                        if (!BuildRelease.IsValidVersionName(value))
                        {
                            return "-afVersionName '" + value + "' no es MAYOR.MENOR.PARCHE (p. ej. 1.2.2)";
                        }

                        o.VersionName = value;
                    }
                    else if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out o.BuildNumber) || o.BuildNumber <= 0)
                    {
                        return "-afBuildNumber '" + value + "' no es un entero positivo";
                    }
                }
            }

            if (o.VersionName == null)
            {
                return "falta -afVersionName (la versión visible, la de Android)";
            }

            if (o.BuildNumber <= 0)
            {
                return "falta -afBuildNumber (CFBundleVersion: mayor que el de la última subida a App Store Connect)";
            }

            if (o.Rehearsal)
            {
                if (idFromArgs)
                {
                    return "identidad: -afRehearsal usa siempre " + ProjectSetup.ApplicationId + " y no admite -afApplicationId";
                }

                o.ApplicationId = null; // la variable del entorno no cuenta en el ensayo
            }
            else
            {
                if (!idFromArgs && !string.IsNullOrWhiteSpace(envApplicationId))
                {
                    o.ApplicationId = envApplicationId!.Trim();
                }

                string? identity = CheckReleaseIdentity(o.ApplicationId);
                if (identity != null)
                {
                    return "identidad: " + identity;
                }
            }

            options = o;
            return null;
        }

        /// <summary>
        /// La identidad de un release (regla dura 6): con ID, distinto del provisional, sin «amazon» y con formato de bundle ID
        /// (el de un paquete de Android vale: letras, dígitos y '_' por segmento). Devuelve el error, o null.
        /// </summary>
        public static string? CheckReleaseIdentity(string? applicationId)
        {
            if (string.IsNullOrEmpty(applicationId))
            {
                return "falta -afApplicationId (o " + BuildRelease.ApplicationIdEnv + "); para probar la configuración de release usa -afRehearsal";
            }

            if (string.Equals(applicationId, ProjectSetup.ApplicationId, StringComparison.OrdinalIgnoreCase))
            {
                return "el ID provisional " + ProjectSetup.ApplicationId + " nunca llega a un build de release";
            }

            if (applicationId!.IndexOf("amazon", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return "el ID de release no lleva la cadena 'amazon' (08 §13.1 #1): " + applicationId;
            }

            return BuildRelease.IsValidPackageName(applicationId) ? null : "'" + applicationId + "' no es un bundle ID válido";
        }

        private static int RunRelease(IosReleaseOptions o)
        {
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.iOS, BuildTarget.iOS))
            {
                Debug.LogError(LogPrefix + "este Editor no tiene el módulo iOS Build Support.");
                return ExitPlatform;
            }

            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.iOS
                && !EditorUserBuildSettings.SwitchActiveBuildTarget(NamedBuildTarget.iOS, BuildTarget.iOS))
            {
                Debug.LogError(LogPrefix + "no se pudo cambiar la plataforma activa a iOS.");
                return ExitPlatform;
            }

            List<string> problems = ProjectSetup.ValidateIos();
            if (problems.Count > 0)
            {
                Debug.LogError(LogPrefix + "Player Settings de iOS distintos de los fijados: " + string.Join("; ", problems)
                    + ". Ejecuta AF.EditorTools.ProjectSetup.ApplyIosDefaults.");
                return ExitSettings;
            }

            List<string>? scenes = EnabledScenes();
            if (scenes == null)
            {
                return ExitNoGameScene;
            }

            NamedBuildTarget ios = NamedBuildTarget.iOS;
            string previousId = PlayerSettings.GetApplicationIdentifier(ios);
            string previousName = PlayerSettings.productName;
            string previousVersion = PlayerSettings.bundleVersion;
            string previousBuild = PlayerSettings.iOS.buildNumber;
            try
            {
                PlayerSettings.SetApplicationIdentifier(ios, o.EffectiveId);
                if (!o.Rehearsal)
                {
                    PlayerSettings.productName = BuildRelease.ReleaseProductName;
                }

                PlayerSettings.bundleVersion = o.VersionName!;
                PlayerSettings.iOS.buildNumber = o.BuildNumber.ToString(CultureInfo.InvariantCulture);
                Debug.Log(LogPrefix + (o.Rehearsal ? "ENSAYO de release (identidad de prueba). " : "RELEASE. ")
                    + "bundleId=" + PlayerSettings.GetApplicationIdentifier(ios) + ", nombre=" + PlayerSettings.productName
                    + ", version=" + PlayerSettings.bundleVersion + ", build=" + PlayerSettings.iOS.buildNumber
                    + ", escenas=" + string.Join(",", scenes));

                Directory.CreateDirectory(OutputDir);
                var options = new BuildPlayerOptions
                {
                    scenes = scenes.ToArray(),
                    locationPathName = XcodeReleaseDir,
                    target = BuildTarget.iOS,
                    targetGroup = BuildTargetGroup.iOS,
                    options = BuildOptions.None,
                };

                Stopwatch watch = Stopwatch.StartNew();
                BuildReport report;
                s_release = o;
                try
                {
                    report = BuildPipeline.BuildPlayer(options);
                }
                finally
                {
                    s_release = null;
                }

                watch.Stop();
                BuildSummary summary = report.summary;
                bool ok = summary.result == BuildResult.Succeeded
                    && Directory.Exists(Path.Combine(XcodeReleaseDir, "Unity-iPhone.xcodeproj"));
                string line = string.Format(CultureInfo.InvariantCulture,
                    "{0}Xcode {1}: resultado={2}, errores={3}, avisos={4}, tiempo={5:F1} s",
                    LogPrefix, XcodeReleaseDir, summary.result, summary.totalErrors, summary.totalWarnings, watch.Elapsed.TotalSeconds);
                if (!ok)
                {
                    Debug.LogError(line);
                    return ExitBuildFailed;
                }

                Debug.Log(line);
                return ExitOk;
            }
            finally
            {
                PlayerSettings.SetApplicationIdentifier(ios, previousId);
                PlayerSettings.productName = previousName;
                PlayerSettings.bundleVersion = previousVersion;
                PlayerSettings.iOS.buildNumber = previousBuild;
                AssetDatabase.SaveAssets();
            }
        }

        // Las escenas habilitadas de Build Settings; null (con el error en el log) si falta Game.unity.
        private static List<string>? EnabledScenes()
        {
            var scenes = new List<string>();
            bool hasGame = false;
            foreach (EditorBuildSettingsScene scene in EditorBuildSettings.scenes)
            {
                if (!scene.enabled || string.IsNullOrEmpty(scene.path))
                {
                    continue;
                }

                scenes.Add(scene.path);
                hasGame |= string.Equals(scene.path, BuildDev.GameScenePath, StringComparison.Ordinal) && File.Exists(scene.path);
            }

            if (hasGame)
            {
                return scenes;
            }

            Debug.LogError(LogPrefix + "Build Settings no incluye " + BuildDev.GameScenePath
                + ". Ejecuta AF.UI.Editor.GameSceneBuilder.CreateGameScene.");
            return null;
        }

        /// <summary>
        /// <c>ITSAppUsesNonExemptEncryption = NO</c> en todos los builds [P]: el juego solo cifra con el HTTPS del sistema (y hashes),
        /// que está exento; así App Store Connect no pregunta por el cifrado en cada subida.
        /// </summary>
        internal static void WriteExportCompliance(string pathToBuiltProject)
        {
            string plist = Path.Combine(pathToBuiltProject, "Info.plist");
            if (!File.Exists(plist))
            {
                throw new InvalidOperationException(LogPrefix + "falta " + plist + ".");
            }

            File.WriteAllText(plist, SetPlistBool(File.ReadAllText(plist), "ITSAppUsesNonExemptEncryption", false));
            Debug.Log(LogPrefix + "Info.plist: ITSAppUsesNonExemptEncryption = NO.");
        }

        /// <summary>Copia <see cref="PrivacyManifestSource"/> a la raíz del proyecto y lo añade a los recursos de la app.</summary>
        internal static void AddPrivacyManifest(string pathToBuiltProject)
        {
            if (!File.Exists(PrivacyManifestSource))
            {
                throw new InvalidOperationException(LogPrefix + "falta " + PrivacyManifestSource + ".");
            }

            const string Name = "PrivacyInfo.xcprivacy";
            File.Copy(PrivacyManifestSource, Path.Combine(pathToBuiltProject, Name), true);
#if UNITY_IOS
            string pbxPath = UnityEditor.iOS.Xcode.PBXProject.GetPBXProjectPath(pathToBuiltProject);
            var pbx = new UnityEditor.iOS.Xcode.PBXProject();
            pbx.ReadFromFile(pbxPath);
            if (pbx.FindFileGuidByProjectPath(Name) == null)
            {
                string guid = pbx.AddFile(Name, Name, UnityEditor.iOS.Xcode.PBXSourceTree.Source);
                pbx.AddFileToBuild(pbx.GetUnityMainTargetGuid(), guid);
                pbx.WriteToFile(pbxPath);
            }
#endif
            Debug.Log(LogPrefix + Name + " de la app añadido al objetivo Unity-iPhone.");
        }

        /// <summary>
        /// Las guardas y añadidos del release: el bundle ID del proyecto exportado es el pedido (nunca el provisional fuera del ensayo),
        /// el App ID de AdMob no es el de ejemplo, la configuración de Firebase es la de prod (<see cref="ProdFirebaseProjectId"/>, con
        /// el mismo bundle ID) y el objetivo lleva el entitlement de App Attest. Lanza <see cref="BuildFailedException"/> si algo falla.
        /// En el ensayo solo comprueba el bundle ID: va con la configuración de dev y nunca se sube.
        /// </summary>
        internal static void ApplyReleaseGuards(string pathToBuiltProject, IosReleaseOptions o)
        {
            string pbxproj = Path.Combine(pathToBuiltProject, "Unity-iPhone.xcodeproj/project.pbxproj");
            string? bundleError = CheckExportedBundleIds(File.ReadAllText(pbxproj), o);
            if (bundleError != null)
            {
                throw new BuildFailedException(LogPrefix + bundleError);
            }

            if (o.Rehearsal)
            {
                Debug.Log(LogPrefix + "ensayo: sin las guardas de AdMob y Firebase de prod ni App Attest.");
                return;
            }

            string info = File.ReadAllText(Path.Combine(pathToBuiltProject, "Info.plist"));
            string? gad = PlistString(info, "GADApplicationIdentifier");
            if (string.IsNullOrEmpty(gad) || gad == SampleGadApplicationId)
            {
                throw new BuildFailedException(LogPrefix + "release con el App ID de AdMob de EJEMPLO (o sin él): pon el de iOS de "
                    + "Parallext en GoogleAdUnits.IosAppId y aplica ProjectSetup.ApplyIosDefaults.");
            }

            // Solo los identificadores públicos del GoogleService-Info.plist que el editor de Firebase copió al proyecto (regla dura 5).
            string firebase = Path.Combine(pathToBuiltProject, "GoogleService-Info.plist");
            string? firebaseError = File.Exists(firebase)
                ? CheckFirebaseRelease(PlistString(File.ReadAllText(firebase), "PROJECT_ID"), PlistString(File.ReadAllText(firebase), "BUNDLE_ID"), o.EffectiveId)
                : "falta GoogleService-Info.plist en el proyecto exportado";
            if (firebaseError != null)
            {
                throw new BuildFailedException(LogPrefix + "Firebase: " + firebaseError + ". El de prod (proyecto " + ProdFirebaseProjectId
                    + ", app de iOS " + o.EffectiveId + ") lo pone el dueño en Assets/_LocalSecrets/ios-prod/ (mac-testflight.md §2.2).");
            }

            AddAppAttestEntitlement(pathToBuiltProject);
            Debug.Log(LogPrefix + "release: bundle ID, AdMob, Firebase de prod (" + ProdFirebaseProjectId + ") y App Attest comprobados.");
        }

        /// <summary>
        /// Null si todos los <c>PRODUCT_BUNDLE_IDENTIFIER</c> del objetivo de la app (los que no son de extensiones ni de tests) son
        /// <see cref="IosReleaseOptions.EffectiveId"/> y, fuera del ensayo, ninguno es el provisional; si no, el error.
        /// </summary>
        public static string? CheckExportedBundleIds(string pbxproj, IosReleaseOptions o)
        {
            int found = 0;
            foreach (Match m in Regex.Matches(pbxproj, @"PRODUCT_BUNDLE_IDENTIFIER = ""?([^;""]+)""?;"))
            {
                string id = m.Groups[1].Value.Trim();
                if (!o.Rehearsal && string.Equals(id, ProjectSetup.ApplicationId, StringComparison.OrdinalIgnoreCase))
                {
                    return "el proyecto exportado lleva el ID provisional " + ProjectSetup.ApplicationId + " (regla dura 6)";
                }

                if (string.Equals(id, o.EffectiveId, StringComparison.Ordinal))
                {
                    found++;
                }
            }

            return found > 0 ? null : "el proyecto exportado no lleva el bundle ID " + o.EffectiveId;
        }

        /// <summary>Null si la configuración de Firebase es la de prod para <paramref name="bundleId"/>; si no, qué falla.</summary>
        public static string? CheckFirebaseRelease(string? projectId, string? plistBundleId, string bundleId)
        {
            if (!string.Equals(projectId, ProdFirebaseProjectId, StringComparison.Ordinal))
            {
                return "el proyecto de Firebase no es el de prod (" + (projectId ?? "sin PROJECT_ID") + ")";
            }

            return string.Equals(plistBundleId, bundleId, StringComparison.Ordinal)
                ? null
                : "su BUNDLE_ID (" + (plistBundleId ?? "ninguno") + ") no es " + bundleId;
        }

        /// <summary>El valor de texto de <paramref name="key"/> en un plist XML, o null.</summary>
        public static string? PlistString(string plist, string key)
        {
            Match m = Regex.Match(plist, "<key>" + Regex.Escape(key) + @"</key>\s*<string>([^<]*)</string>");
            return m.Success ? System.Net.WebUtility.HtmlDecode(m.Groups[1].Value) : null;
        }

        /// <summary>El plist de entitlements con App Attest en producción (vale también en TestFlight).</summary>
        public static string AppAttestEntitlementsPlist()
        {
            return "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n"
                + "<!DOCTYPE plist PUBLIC \"-//Apple//DTD PLIST 1.0//EN\" \"http://www.apple.com/DTDs/PropertyList-1.0.dtd\">\n"
                + "<plist version=\"1.0\">\n<dict>\n"
                + "  <key>" + AppAttestEntitlement + "</key>\n  <string>production</string>\n"
                + "</dict>\n</plist>\n";
        }

        // Escribe ReleaseEntitlementsPath (o le añade la clave, si Unity o un plugin ya pusieron uno) y lo enlaza en el objetivo.
        private static void AddAppAttestEntitlement(string pathToBuiltProject)
        {
#if UNITY_IOS
            string pbxPath = UnityEditor.iOS.Xcode.PBXProject.GetPBXProjectPath(pathToBuiltProject);
            var pbx = new UnityEditor.iOS.Xcode.PBXProject();
            pbx.ReadFromFile(pbxPath);
            string target = pbx.GetUnityMainTargetGuid();
            string? existing = pbx.GetBuildPropertyForAnyConfig(target, "CODE_SIGN_ENTITLEMENTS");
            string relative = string.IsNullOrEmpty(existing) ? ReleaseEntitlementsPath : existing!;
            string full = Path.Combine(pathToBuiltProject, relative);
            string text = File.Exists(full) ? File.ReadAllText(full) : AppAttestEntitlementsPlist();
            if (!text.Contains("<key>" + AppAttestEntitlement + "</key>"))
            {
                text = SetPlistString(text, AppAttestEntitlement, "production");
            }

            File.WriteAllText(full, text);
            if (pbx.FindFileGuidByProjectPath(relative) == null)
            {
                pbx.AddFile(relative, relative, UnityEditor.iOS.Xcode.PBXSourceTree.Source);
            }

            pbx.SetBuildProperty(target, "CODE_SIGN_ENTITLEMENTS", relative);
            pbx.WriteToFile(pbxPath);
            Debug.Log(LogPrefix + "entitlements: " + relative + " con " + AppAttestEntitlement + " = production.");
#else
            throw new BuildFailedException(LogPrefix + "App Attest necesita el módulo iOS (UnityEditor.iOS.Xcode).");
#endif
        }
    }
}
