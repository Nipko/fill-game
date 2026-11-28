#nullable enable
using System;

namespace AF.Platform
{
    /// <summary>
    /// Hoja nativa para compartir texto plano (D-070; T4): en Android <c>Intent.ACTION_SEND</c> con <c>createChooser</c>, en
    /// iOS <c>UIActivityViewController</c>, sin SDK ni permisos. En Editor y tests, <see cref="FakeShareSheet"/>.
    /// </summary>
    public interface IShareSheet
    {
        /// <summary>Abre la hoja de compartir con <paramref name="text"/> y el título <paramref name="chooserTitle"/>.</summary>
        bool ShareText(string text, string chooserTitle);
    }

    /// <summary>Implementación falsa de <see cref="IShareSheet"/> para Editor y tests.</summary>
    public sealed class FakeShareSheet : IShareSheet
    {
        /// <summary>Valor devuelto por <see cref="ShareText"/> (true por defecto).</summary>
        public bool Result { get; set; } = true;

        /// <summary>Último texto compartido, o null.</summary>
        public string? LastText { get; private set; }

        /// <summary>Último título del selector, o null.</summary>
        public string? LastTitle { get; private set; }

        /// <summary>Veces que se llamó a <see cref="ShareText"/>.</summary>
        public int CallCount { get; private set; }

        /// <inheritdoc />
        public bool ShareText(string text, string chooserTitle)
        {
            if (text == null)
            {
                throw new ArgumentNullException(nameof(text));
            }

            LastText = text;
            LastTitle = chooserTitle;
            CallCount++;
            return Result;
        }
    }
}
