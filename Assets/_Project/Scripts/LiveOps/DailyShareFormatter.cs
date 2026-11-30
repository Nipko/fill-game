#nullable enable
using System;
using System.Collections.Generic;
using System.Text;

namespace AF.LiveOps
{
    /// <summary>
    /// Constructor puro del texto para compartir el Reto del río al estilo Wordle (D-070; T4).
    /// Sin motor, determinista y sin datos personales (13+: nunca incluye nombre, avatar, país ni ID de cuenta).
    /// </summary>
    public static class DailyShareFormatter
    {
        /// <summary>Olas de la banda del Reto (1..3: 🌊, 🌊🌊, 🌊🌊🌊).</summary>
        public static string WavesForBand(int band)
        {
            if (band <= 1)
            {
                return "\U0001F30A";
            }

            if (band == 2)
            {
                return "\U0001F30A\U0001F30A";
            }

            return "\U0001F30A\U0001F30A\U0001F30A";
        }

        /// <summary>
        /// Cuadrado de color emoji asignado de forma determinista al tinte <paramref name="tint"/> (1..14)
        /// usando los 9 cuadrados estándar (🟥🟧🟨🟩🟦🟪🟫⬛⬜). Decorativo, sin destripar la solución.
        /// </summary>
        public static string ColorSquareForTint(int tint)
        {
            switch (tint)
            {
                case 1: return "\U0001F7EA";  // Açaí -> 🟪
                case 2: return "\U0001F7E7";  // Aguaje -> 🟧
                case 3: return "\U0001F7E9";  // Limón -> 🟩
                case 4: return "\U0001F7E5";  // Camu-camu -> 🟥
                case 5: return "\u2B1C";      // Copoazú -> ⬜
                case 6: return "\U0001F7EA";  // Pitahaya -> 🟪
                case 7: return "\U0001F7E8";  // Maracuyá -> 🟨
                case 8: return "\U0001F7E6";  // Uva amazónica -> 🟦
                case 9: return "\U0001F7EB";  // Cacao -> 🟫
                case 10: return "\U0001F7E5"; // Guaraná -> 🟥
                case 11: return "\U0001F7EA"; // Caimito -> 🟪
                case 12: return "\U0001F7E9"; // Araçá -> 🟩
                case 13: return "\u2B1B";     // Bacaba -> ⬛
                case 14: return "\U0001F7E8"; // Piquía -> 🟨
                default: return "\U0001F7E6"; // Respaldo agua -> 🟦
            }
        }

        /// <summary>
        /// Fila de cuadrados de color para los tintes distintos de <paramref name="tintIds"/> en el orden recibido.
        /// Ignora tintes no positivos y no duplica IDs.
        /// </summary>
        public static string PaletteLine(IReadOnlyList<int>? tintIds)
        {
            if (tintIds == null || tintIds.Count == 0)
            {
                return string.Empty;
            }

            var sb = new StringBuilder(tintIds.Count * 2);
            int seenMask = 0;
            for (int i = 0; i < tintIds.Count; i++)
            {
                int tint = tintIds[i];
                if (tint <= 0 || tint > 30)
                {
                    continue;
                }

                int bit = 1 << tint;
                if ((seenMask & bit) != 0)
                {
                    continue;
                }

                seenMask |= bit;
                sb.Append(ColorSquareForTint(tint));
            }

            return sb.ToString();
        }

        /// <summary>
        /// Compone la línea de estadísticas del texto compartido con el check emoji (fuera de la tabla de fuentes del juego):
        /// <c>✅ 14 vertidos · sin ayudas · racha 5</c> (racha omitida si es null o vacía).
        /// </summary>
        public static string StatsLine(string poursText, string aidsText, string? streakText = null)
        {
            if (string.IsNullOrEmpty(streakText))
            {
                return "\u2705 " + poursText + " \u00B7 " + aidsText;
            }

            return "\u2705 " + poursText + " \u00B7 " + aidsText + " \u00B7 " + streakText;
        }

        /// <summary>
        /// Compone el mensaje completo de 4 líneas (o 3 si no hay paleta): cabecera, cuadrados de color, estadísticas y enlace.
        /// <paramref name="shareUrl"/> es el enlace corto que la web redirige a la tienda con UTM (D-070, P4); lo da la clave de
        /// Remote Config <c>ui_share_daily_url</c> (08 §9), nunca el código (los identificadores no llevan la marca). Vacío o
        /// null: sin la línea del enlace.
        /// </summary>
        public static string Format(string headerLine, IReadOnlyList<int>? tintIds, string statsLine, string? shareUrl)
        {
            if (headerLine == null)
            {
                throw new ArgumentNullException(nameof(headerLine));
            }

            if (statsLine == null)
            {
                throw new ArgumentNullException(nameof(statsLine));
            }

            string palette = PaletteLine(tintIds);
            var sb = new StringBuilder(128);
            sb.Append(headerLine).Append('\n');
            if (palette.Length > 0)
            {
                sb.Append(palette).Append('\n');
            }

            if (statsLine.Length > 0)
            {
                sb.Append(statsLine);
            }

            string url = shareUrl == null ? string.Empty : shareUrl.Trim();
            if (url.Length > 0)
            {
                if (statsLine.Length > 0)
                {
                    sb.Append('\n');
                }

                sb.Append(url);
            }

            return sb.ToString();
        }
    }
}
