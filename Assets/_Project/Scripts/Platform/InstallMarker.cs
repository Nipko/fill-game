#nullable enable
namespace AF.Platform
{
    /// <summary>
    /// La marca de esta instalación, para saber si el perfil llegó por la copia de seguridad de Android (D-072): una marca en
    /// <c>noBackupFilesDir</c>, que ni la copia automática ni la transferencia entre teléfonos llevan, y un flag en <c>PlayerPrefs</c>,
    /// que sí viaja con el perfil. Con las fechas del paquete para los perfiles anteriores a la marca. Sin motor: la implementación
    /// del teléfono es <c>AF.UI.AndroidInstallMarker</c>; la de los tests, <see cref="FakeInstallMarker"/>.
    /// </summary>
    public interface IInstallMarker
    {
        /// <summary>Hay marca que leer (solo en un teléfono Android; en el Editor y en el iPhone, false y nada cambia).</summary>
        bool Available { get; }

        /// <summary>La marca de <c>noBackupFilesDir</c> existe: este perfil ya arrancó en esta instalación.</summary>
        bool MarkerExists { get; }

        /// <summary>El flag de <c>PlayerPrefs</c> (copiado con el perfil): el perfil arrancó en alguna instalación con la marca.</summary>
        bool FlagSet { get; }

        /// <summary><c>PackageInfo.firstInstallTime</c> en ms (0 si no se pudo leer).</summary>
        long FirstInstallMs { get; }

        /// <summary><c>PackageInfo.lastUpdateTime</c> en ms (0 si no se pudo leer).</summary>
        long LastUpdateMs { get; }

        /// <summary>Escribe la marca y el flag (idempotente).</summary>
        void Mark();
    }

    /// <summary>
    /// ¿El perfil se restauró desde la copia de seguridad de Android en una instalación nueva? (D-072). La edad y el consentimiento
    /// son del dispositivo (08 §7; Q-B12-8 (a), como en <c>CloudMerge</c>), así que entonces se vuelven a preguntar; el progreso se
    /// queda.
    /// <list type="bullet">
    /// <item>Con la marca de <c>noBackupFilesDir</c>: no (es la misma instalación; una actualización la conserva).</item>
    /// <item>Sin la marca y con el flag de <c>PlayerPrefs</c>: sí (el flag solo se escribe junto a una marca, y la marca no viaja).</item>
    /// <item>Sin las dos (perfiles de versiones anteriores a la marca): sí solo si el paquete se instaló de cero y no se actualizó
    /// (<c>firstInstallTime</c> = <c>lastUpdateTime</c>); una actualización desde una versión sin la marca tiene
    /// <c>lastUpdateTime</c> mayor y no pregunta. Sin las fechas, no.</item>
    /// </list>
    /// </summary>
    public static class BackupRestorePolicy
    {
        /// <summary>Lo de arriba con <paramref name="marker"/>; false si no está disponible.</summary>
        public static bool IsRestored(IInstallMarker? marker)
        {
            if (marker == null || !marker.Available)
            {
                return false;
            }

            return IsRestored(marker.MarkerExists, marker.FlagSet, marker.FirstInstallMs, marker.LastUpdateMs);
        }

        /// <summary>Lo de arriba con los valores sueltos.</summary>
        public static bool IsRestored(bool markerExists, bool flagSet, long firstInstallMs, long lastUpdateMs)
        {
            if (markerExists)
            {
                return false;
            }

            if (flagSet)
            {
                return true;
            }

            return firstInstallMs > 0 && firstInstallMs == lastUpdateMs;
        }
    }

    /// <summary><see cref="IInstallMarker"/> en memoria para los tests.</summary>
    public sealed class FakeInstallMarker : IInstallMarker
    {
        /// <inheritdoc />
        public bool Available { get; set; } = true;

        /// <inheritdoc />
        public bool MarkerExists { get; set; }

        /// <inheritdoc />
        public bool FlagSet { get; set; }

        /// <inheritdoc />
        public long FirstInstallMs { get; set; }

        /// <inheritdoc />
        public long LastUpdateMs { get; set; }

        /// <summary>Veces que se llamó a <see cref="Mark"/>.</summary>
        public int MarkCount { get; private set; }

        /// <inheritdoc />
        public void Mark()
        {
            MarkerExists = true;
            FlagSet = true;
            MarkCount++;
        }
    }
}
