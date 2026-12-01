#nullable enable
using AF.Platform;
using NUnit.Framework;

namespace AF.Tests.EditMode
{
    /// <summary>
    /// D-072: cuándo un perfil llegó por la copia de seguridad de Android a una instalación nueva (<see cref="BackupRestorePolicy"/>),
    /// para volver a pedir la edad y el consentimiento sin perder el progreso.
    /// </summary>
    public sealed class BackupRestoreTests
    {
        private const long Installed = 1_764_000_000_000L;

        [Test]
        public void WithTheMarker_ItIsTheSameInstall()
        {
            Assert.That(BackupRestorePolicy.IsRestored(true, true, Installed, Installed), Is.False);
            Assert.That(BackupRestorePolicy.IsRestored(true, false, Installed, Installed + 1), Is.False, "una actualización conserva noBackupFilesDir");
        }

        [Test]
        public void WithoutTheMarker_ButWithTheFlag_ItWasRestored()
        {
            Assert.That(BackupRestorePolicy.IsRestored(false, true, Installed, Installed), Is.True);
            Assert.That(BackupRestorePolicy.IsRestored(false, true, Installed, Installed + 5000), Is.True, "aunque Play actualice antes de abrir");
            Assert.That(BackupRestorePolicy.IsRestored(false, true, 0, 0), Is.True, "sin fechas, el flag basta");
        }

        [Test]
        public void ProfilesFromBeforeTheMarker_AFreshInstallIsARestore_AnUpdateIsNot()
        {
            Assert.That(BackupRestorePolicy.IsRestored(false, false, Installed, Installed), Is.True, "instalada de cero con perfil: la copia");
            Assert.That(BackupRestorePolicy.IsRestored(false, false, Installed, Installed + 86_400_000L), Is.False, "actualización desde 1.2");
            Assert.That(BackupRestorePolicy.IsRestored(false, false, 0, 0), Is.False, "sin fechas, no");
        }

        [Test]
        public void WithoutAMarker_NothingIsRestored()
        {
            Assert.That(BackupRestorePolicy.IsRestored(null), Is.False);
            Assert.That(BackupRestorePolicy.IsRestored(new FakeInstallMarker { Available = false, FlagSet = true }), Is.False, "el Editor y el iPhone");
        }

        [Test]
        public void Mark_WritesBoth_AndTheNextBootIsNotARestore()
        {
            var marker = new FakeInstallMarker { FirstInstallMs = Installed, LastUpdateMs = Installed };
            Assert.That(BackupRestorePolicy.IsRestored(marker), Is.True);
            marker.Mark();
            Assert.That(marker.MarkerExists, Is.True);
            Assert.That(marker.FlagSet, Is.True);
            Assert.That(BackupRestorePolicy.IsRestored(marker), Is.False);

            marker.MarkerExists = false; // reinstalada: la copia trae el flag, no la marca
            Assert.That(BackupRestorePolicy.IsRestored(marker), Is.True);
        }
    }
}
