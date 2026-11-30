#nullable enable
using UnityEngine;

namespace AF.Presentation
{
    /// <summary>
    /// Adornos de Artesanías para la canoa de Capi en el Mapa (T11), por código y sin texturas nuevas del artista (D-052), en la
    /// familia de D-003 (madera, fibra y luz de juego):
    /// <list type="bullet">
    /// <item><see cref="CanoeCanopy"/>: el toldo de palma (<c>canoe_palm_canopy</c>, 5.000 semillas). Antes era un rectángulo verde
    /// pequeño que no se reconocía (observación 7 de la prueba de la 1.2.0 del 2026-11-30); ahora, dos varas de madera clavadas en
    /// la borda, por delante y por detrás de Capi, con una techumbre en arco de hojas de palma encima: los folíolos en espiga hacia
    /// el lomo claro y el borde de abajo deshilachado en puntas de hoja.</item>
    /// </list>
    /// Perezosas: nada se crea al construir <see cref="ProceduralArt"/>.
    /// </summary>
    public sealed partial class ProceduralArt
    {
        /// <summary>Ancho del toldo de palma (dp de diseño de la canoa de <see cref="CapiCanoeDesignWidthDp"/> dp).</summary>
        public const float CanopyWidthDp = 42f;

        /// <summary>Alto del toldo de palma, de la borda a lo alto del lomo (dp de diseño).</summary>
        public const float CanopyHeightDp = 31f;

        /// <summary>Centro de la techumbre en x (dp del sprite): el arco es simétrico alrededor.</summary>
        private const float CanopyMid = 21f;

        /// <summary>Media anchura de la techumbre (dp).</summary>
        private const float CanopyHalf = 20f;

        /// <summary>Las dos varas, en x (dp del sprite).</summary>
        private const float CanopyPoleA = 5f;

        private const float CanopyPoleB = 37f;

        private Sprite? _canoeCanopy;

        /// <summary>
        /// El toldo de palma de la canoa del Mapa: <see cref="CanopyWidthDp"/> × <see cref="CanopyHeightDp"/> dp, pivote en el centro,
        /// sin tinte (lleva sus colores).
        /// </summary>
        public Sprite CanoeCanopy => _canoeCanopy != null ? _canoeCanopy : (_canoeCanopy = BuildCanoeCanopy());

        // El toldo en dp (origen abajo a la izquierda, y hacia arriba): las dos varas de madera y, encima, la techumbre en arco de
        // hojas de palma: verde claro arriba y más hondo hacia el borde, folíolos en espiga (líneas oscuras que bajan desde el lomo
        // hacia fuera), el lomo atado en paja clara y el borde de abajo en puntas de hoja. Contorno de tinta de 1 dp y la luz arriba
        // a la izquierda (07 §1.1).
        private Sprite BuildCanoeCanopy()
        {
            return MakeSprite(PaintCanoeCanopy(), "craft_canoe_canopy", new Vector2(0.5f, 0.5f), Vector4.zero, UiPxPerDp);
        }

        /// <summary>Pinta el toldo de palma a <see cref="UiPxPerDp"/> (tests: sus píxeles; el sprite, con <see cref="CanoeCanopy"/>).</summary>
        internal static PixelCanvas PaintCanoeCanopy()
        {
            float k = UiPxPerDp;
            int w = Mathf.RoundToInt(CanopyWidthDp * k);
            int h = Mathf.RoundToInt(CanopyHeightDp * k);
            var pc = new PixelCanvas(w, h);
            Color ink = Palette.Groove;
            float o = 1f * k; // contorno (px)

            // Las varas, de la borda (y = 1,5) a dentro de la techumbre.
            float poleTop = 24f * k;
            pc.FillRoundedRect((CanopyPoleA - 0.9f) * k - o, 1.5f * k - o, (CanopyPoleA + 0.9f) * k + o, poleTop, 0.9f * k + o, ink);
            pc.FillRoundedRect((CanopyPoleB - 0.9f) * k - o, 1.5f * k - o, (CanopyPoleB + 0.9f) * k + o, poleTop, 0.9f * k + o, ink);
            pc.FillRoundedRect((CanopyPoleA - 0.9f) * k, 1.5f * k, (CanopyPoleA + 0.9f) * k, poleTop, 0.9f * k, Palette.DockLight);
            pc.FillRoundedRect((CanopyPoleB - 0.9f) * k, 1.5f * k, (CanopyPoleB + 0.9f) * k, poleTop, 0.9f * k, Palette.DockLight);
            pc.FillRoundedRect((CanopyPoleA + 0.1f) * k, 1.5f * k, (CanopyPoleA + 0.9f) * k, poleTop, 0.4f * k, Palette.DockShadow);
            pc.FillRoundedRect((CanopyPoleB + 0.1f) * k, 1.5f * k, (CanopyPoleB + 0.9f) * k, poleTop, 0.4f * k, Palette.DockShadow);

            Color light = Palette.FamilyLeaf.Light;
            Color leaf = Palette.FamilyLeaf.Base;
            Color deep = Palette.FamilyLeaf.Deep;
            Color straw = Color.Lerp(Palette.FamilyLeaf.Light, Palette.Cream, 0.55f);
            for (int y = 0; y < h; y++)
            {
                float yd = (y + 0.5f) / k;
                for (int x = 0; x < w; x++)
                {
                    float xd = (x + 0.5f) / k;
                    float d = CanopyDistance(xd, yd, out float top, out float rim);
                    float cov = PixelCanvas.Coverage((d - 1f) * k);
                    if (cov <= 0f)
                    {
                        continue;
                    }

                    pc.Blend(x, y, ink, cov);
                    float inside = PixelCanvas.Coverage(d * k);
                    if (inside <= 0f)
                    {
                        continue;
                    }

                    // Del lomo (0) al borde de las puntas (1): verde claro arriba, hondo abajo.
                    float t = Mathf.Clamp01((top - yd) / Mathf.Max(0.5f, top - (rim - 2.5f)));
                    Color c = Color.Lerp(light, leaf, Mathf.Clamp01(t * 1.4f));
                    if (yd < rim)
                    {
                        c = Color.Lerp(leaf, deep, 0.55f); // las puntas de hoja que cuelgan
                    }

                    // Folíolos en espiga: líneas que bajan desde el lomo hacia fuera, cada 2,4 dp.
                    float s = Mathf.Repeat((Mathf.Abs(xd - CanopyMid) * 0.65f) + (top - yd), 2.4f) / 2.4f;
                    if (s < 0.24f && top - yd > 0.9f)
                    {
                        c = Color.Lerp(c, deep, 0.6f);
                    }

                    // El lomo atado: una banda de paja clara de 0,9 dp bajo el canto de arriba.
                    if (top - yd < 0.9f)
                    {
                        c = straw;
                    }

                    // La luz arriba a la izquierda.
                    if (xd < CanopyMid && top - yd < 2.2f)
                    {
                        c = Color.Lerp(c, Color.white, 0.18f);
                    }

                    c.a = 1f;
                    pc.Blend(x, y, c, inside);
                }
            }

            return pc;
        }

        // Distancia con signo (dp, negativa dentro) a la techumbre: un arco entre el lomo (top) y el borde (rim), con puntas de hoja
        // de 2,5 dp que cuelgan del borde cada 3 dp. No es una distancia exacta en las puntas, pero basta para el borde suave de 1 px.
        private static float CanopyDistance(float x, float y, out float top, out float rim)
        {
            float u = Mathf.Clamp((x - CanopyMid) / CanopyHalf, -1f, 1f);
            float arch = 1f - (u * u);
            top = 24.5f + (5.5f * arch);
            rim = 21.5f + (4.5f * arch);
            float f = Mathf.Repeat(x - 1f, 3f) / 3f;
            float tip = 2.5f * (1f - Mathf.Abs((2f * f) - 1f));
            float d = Mathf.Max(y - top, (rim - tip) - y);
            return Mathf.Max(d, Mathf.Abs(x - CanopyMid) - CanopyHalf);
        }
    }
}
