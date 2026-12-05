#nullable enable
using System.IO;
using System.Xml;
using AF.EditorTools;
using NUnit.Framework;

namespace AF.Tests.EditMode
{
    /// <summary>
    /// El export de release de iOS (fase M5a de <c>mac-testflight.md</c>): argumentos, identidad (regla dura 6: el provisional nunca
    /// llega a un release y el ID definitivo no vive en el código), guardas del proyecto exportado y el manifiesto de privacidad.
    /// </summary>
    public sealed class IosReleaseExportTests
    {
        private const string ReleaseId = "com.example.game"; // nunca el ID definitivo en el código (regla dura 6)

        [Test]
        public void Release_TakesIdFromArgs_VersionAndBuild()
        {
            string? error = BuildIos.ParseReleaseArgs(
                new[] { "Unity", "-afApplicationId", ReleaseId, "-afVersionName", "1.2.2", "-afBuildNumber", "7" }, null,
                out BuildIos.IosReleaseOptions? o);
            Assert.That(error, Is.Null);
            Assert.That(o!.EffectiveId, Is.EqualTo(ReleaseId));
            Assert.That(o.VersionName, Is.EqualTo("1.2.2"));
            Assert.That(o.BuildNumber, Is.EqualTo(7));
            Assert.That(o.Rehearsal, Is.False);
        }

        [Test]
        public void Release_TakesIdFromEnvironment_WhenNotInArgs()
        {
            string? error = BuildIos.ParseReleaseArgs(new[] { "-afVersionName", "1.2.2", "-afBuildNumber", "1" }, " " + ReleaseId + " ",
                out BuildIos.IosReleaseOptions? o);
            Assert.That(error, Is.Null);
            Assert.That(o!.EffectiveId, Is.EqualTo(ReleaseId));
        }

        [Test]
        public void Release_WithoutId_OrWithTheProvisionalOne_Fails()
        {
            Assert.That(BuildIos.ParseReleaseArgs(new[] { "-afVersionName", "1.2.2", "-afBuildNumber", "1" }, null, out _),
                Does.StartWith("identidad"));
            Assert.That(BuildIos.ParseReleaseArgs(new[] { "-afVersionName", "1.2.2", "-afBuildNumber", "1" }, ProjectSetup.ApplicationId, out _),
                Does.StartWith("identidad"));
            Assert.That(BuildIos.CheckReleaseIdentity("COM.AMAZONFILL.DEV"), Is.Not.Null);
            Assert.That(BuildIos.CheckReleaseIdentity("com.amazon.tintalu"), Is.Not.Null);
            Assert.That(BuildIos.CheckReleaseIdentity("tintalu"), Is.Not.Null);
            Assert.That(BuildIos.CheckReleaseIdentity(ReleaseId), Is.Null);
        }

        [Test]
        public void Rehearsal_UsesTheProvisionalId_IgnoresTheEnvironment_AndRejectsAnIdArg()
        {
            string? error = BuildIos.ParseReleaseArgs(new[] { "-afRehearsal", "-afVersionName", "1.2.2", "-afBuildNumber", "1" }, ReleaseId,
                out BuildIos.IosReleaseOptions? o);
            Assert.That(error, Is.Null);
            Assert.That(o!.EffectiveId, Is.EqualTo(ProjectSetup.ApplicationId));
            Assert.That(BuildIos.ParseReleaseArgs(
                new[] { "-afRehearsal", "-afApplicationId", ReleaseId, "-afVersionName", "1.2.2", "-afBuildNumber", "1" }, null, out _),
                Does.StartWith("identidad"));
        }

        [TestCase("1.2", "1")]
        [TestCase("1.2.2", "0")]
        [TestCase("1.2.2", "x")]
        [TestCase(null, "1")]
        [TestCase("1.2.2", null)]
        public void BadVersionOrBuild_Fails(string? version, string? build)
        {
            var args = new System.Collections.Generic.List<string> { "-afApplicationId", ReleaseId };
            if (version != null)
            {
                args.Add("-afVersionName");
                args.Add(version);
            }

            if (build != null)
            {
                args.Add("-afBuildNumber");
                args.Add(build);
            }

            string? error = BuildIos.ParseReleaseArgs(args.ToArray(), null, out BuildIos.IosReleaseOptions? o);
            Assert.That(error, Is.Not.Null);
            Assert.That(error, Does.Not.StartWith("identidad"));
            Assert.That(o, Is.Null);
        }

        [Test]
        public void ExportedProject_MustCarryTheReleaseId_AndNeverTheProvisional()
        {
            var release = new BuildIos.IosReleaseOptions { ApplicationId = ReleaseId, VersionName = "1.2.2", BuildNumber = 1 };
            string good = "PRODUCT_BUNDLE_IDENTIFIER = " + ReleaseId + ";\nPRODUCT_BUNDLE_IDENTIFIER = \"" + ReleaseId + "\";\n";
            Assert.That(BuildIos.CheckExportedBundleIds(good, release), Is.Null);
            Assert.That(BuildIos.CheckExportedBundleIds(good + "PRODUCT_BUNDLE_IDENTIFIER = com.amazonfill.dev;\n", release), Is.Not.Null);
            Assert.That(BuildIos.CheckExportedBundleIds("PRODUCT_BUNDLE_IDENTIFIER = com.other.app;\n", release), Is.Not.Null);

            var rehearsal = new BuildIos.IosReleaseOptions { Rehearsal = true, VersionName = "1.2.2", BuildNumber = 1 };
            Assert.That(BuildIos.CheckExportedBundleIds("PRODUCT_BUNDLE_IDENTIFIER = com.amazonfill.dev;\n", rehearsal), Is.Null);
        }

        [Test]
        public void Firebase_InRelease_IsTheProdProject_ForThisBundle()
        {
            Assert.That(BuildIos.CheckFirebaseRelease(BuildIos.ProdFirebaseProjectId, ReleaseId, ReleaseId), Is.Null);
            Assert.That(BuildIos.CheckFirebaseRelease("fill-dev-e75a2", ReleaseId, ReleaseId), Is.Not.Null);
            Assert.That(BuildIos.CheckFirebaseRelease(BuildIos.ProdFirebaseProjectId, ProjectSetup.ApplicationId, ReleaseId), Is.Not.Null);
            Assert.That(BuildIos.CheckFirebaseRelease(null, null, ReleaseId), Is.Not.Null);
        }

        [Test]
        public void PlistString_ReadsAKey_AndTheEntitlementsCarryAppAttestInProduction()
        {
            string entitlements = BuildIos.AppAttestEntitlementsPlist();
            Assert.That(BuildIos.PlistString(entitlements, BuildIos.AppAttestEntitlement), Is.EqualTo("production"));
            Assert.That(BuildIos.PlistString(entitlements, "nada"), Is.Null);
            var doc = new XmlDocument { XmlResolver = null };
            doc.LoadXml(entitlements.Replace("<!DOCTYPE plist PUBLIC \"-//Apple//DTD PLIST 1.0//EN\" \"http://www.apple.com/DTDs/PropertyList-1.0.dtd\">\n", string.Empty));
            Assert.That(doc.DocumentElement!.Name, Is.EqualTo("plist"));
        }

        [Test]
        public void ExportCompliance_IsNo()
        {
            string plist = "<plist version=\"1.0\">\n<dict>\n</dict>\n</plist>\n";
            string set = BuildIos.SetPlistBool(plist, "ITSAppUsesNonExemptEncryption", false);
            Assert.That(set, Does.Contain("<key>ITSAppUsesNonExemptEncryption</key>\n  <false/>"));
        }

        [Test]
        public void PrivacyManifest_DeclaresTheOwnRequiredReasonApis_AndNoTracking()
        {
            string text = File.ReadAllText(BuildIos.PrivacyManifestSource);
            Assert.That(text, Does.Contain("<key>NSPrivacyTracking</key>\n\t<false/>"));
            Assert.That(text, Does.Contain("NSPrivacyAccessedAPICategoryUserDefaults"));
            Assert.That(text, Does.Contain("CA92.1"));
            Assert.That(text, Does.Contain("NSPrivacyAccessedAPICategorySystemBootTime"));
            Assert.That(text, Does.Contain("35F9.1"));
            var doc = new XmlDocument { XmlResolver = null, PreserveWhitespace = false };
            var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore };
            using (XmlReader reader = XmlReader.Create(new StringReader(text), settings))
            {
                doc.Load(reader);
            }

            Assert.That(doc.DocumentElement!.Name, Is.EqualTo("plist"));
        }
    }
}
