#nullable enable
using AF.Presentation;
using AF.UI;
using NUnit.Framework;
using UnityEngine;

namespace AF.Tests.EditMode
{
    /// <summary>
    /// El toldo de palma de la canoa del Mapa (Artesanías, <c>canoe_palm_canopy</c>; observación 7 de la prueba de la 1.2.0 del
    /// 2026-11-30: era un rectángulo verde pequeño): por código (D-052), con dos varas en la borda, hueco entre ellas para que Capi
    /// se vea, una techumbre verde en arco y el borde de abajo en puntas de hoja.
    /// </summary>
    public sealed class CanoeCanopyArtTests
    {
        private ProceduralArt _art = null!;

        [OneTimeSetUp]
        public void CreateArt()
        {
            _art = new ProceduralArt("white");
        }

        [OneTimeTearDown]
        public void DisposeArt()
        {
            _art.Dispose();
        }

        [Test]
        public void TheSprite_Measures42x31dp_CentredPivot()
        {
            Sprite s = _art.CanoeCanopy;
            float k = ProceduralArt.UiPxPerDp;
            Assert.That(s.rect.width, Is.EqualTo(Mathf.Round(ProceduralArt.CanopyWidthDp * k)));
            Assert.That(s.rect.height, Is.EqualTo(Mathf.Round(ProceduralArt.CanopyHeightDp * k)));
            Assert.That(s.pivot / s.rect.size, Is.EqualTo(new Vector2(0.5f, 0.5f)));
            Assert.That(_art.CanoeCanopy, Is.SameAs(s), "perezoso: uno solo");
        }

        [Test]
        public void ThePixels_ReadAsAPalmAwning()
        {
            PixelCanvas pc = ProceduralArt.PaintCanoeCanopy();
            try
            {
                float k = ProceduralArt.UiPxPerDp;
                Color At(float xDp, float yDp) => pc.Get(Mathf.FloorToInt(xDp * k), Mathf.FloorToInt(yDp * k));

                // Las dos varas de madera en la borda (más rojo que verde).
                foreach (float x in new[] { 5f, 37f })
                {
                    Color pole = At(x - 0.4f, 10f);
                    Assert.That(pole.a, Is.GreaterThan(0.9f), "la vara en x = " + x);
                    Assert.That(pole.r, Is.GreaterThan(pole.g), "de madera");
                }

                // Entre las varas, bajo la techumbre, hueco: Capi se ve.
                Assert.That(At(21f, 10f).a, Is.LessThan(0.05f));
                Assert.That(At(21f, 18f).a, Is.LessThan(0.05f));

                // La techumbre: verde y opaca, en arco (más alta en el centro que en los extremos).
                Color thatch = At(21f, 28f);
                Assert.That(thatch.a, Is.GreaterThan(0.9f));
                Assert.That(thatch.g, Is.GreaterThan(thatch.r).And.GreaterThan(thatch.b), "de hojas de palma");
                Assert.That(At(21f, 29.6f).a, Is.GreaterThan(0.5f), "el lomo, alto en el centro");
                Assert.That(At(3f, 29.6f).a, Is.LessThan(0.05f), "y bajo en los extremos");

                // El borde de abajo en puntas de hoja: una punta cuelga (x = 20,5) y entre dos puntas (x = 22) no hay nada.
                Assert.That(At(20.5f, 24.3f).a, Is.GreaterThan(0.9f), "la punta de una hoja");
                Assert.That(At(22f, 24.3f).a, Is.LessThan(0.05f), "el hueco entre dos puntas");
            }
            finally
            {
                pc.Release();
            }
        }

        [Test]
        public void TheCanopyTop_IsWhereTheRigPutsIt()
        {
            // La techumbre llega a y = 46,5 dp de diseño (el centro en 31 y la mitad de 31 dp de alto): por encima de la canoa de 44.
            Assert.That(CapiRigView.CanopyTopDp, Is.EqualTo(46.5f).Within(1e-4f));
            Assert.That(CapiRigView.CanopyTopDp, Is.GreaterThan(ProceduralArt.CapiCanoeDesignHeightDp));
        }

        // Observación 4 de la prueba de la 1.2.1: el guía que espera encima de la canoa (Rosa o el bufeo) se pintaba sobre la
        // techumbre. Con el toldo, su panza queda por encima de ella con su margen; sin toldo, donde siempre.
        [TestCase(RiverMapScreen.GuideWorldDp, ProceduralArt.CapiCanoeDesignHeightDp, 1f, TestName = "GuideClearsTheCanopy_World")]
        [TestCase(RiverMapScreen.GuideBasinDp, ProceduralArt.MapCanoeHeightDp, ProceduralArt.MapCanoeWidthDp / ProceduralArt.CapiCanoeDesignWidthDp, TestName = "GuideClearsTheCanopy_Basin")]
        public void TheWaitingGuide_FloatsAboveTheCanopy(float guideWidth, float canoeHeight, float capiScale)
        {
            float roof = (CapiRigView.CanopyTopDp * capiScale) - (canoeHeight * RiverMapScreen.CanoePivotY);
            float belly = RiverMapScreen.GuidePivotY * guideWidth * ProceduralArt.RosaHeightDp / ProceduralArt.RosaWidthDp;

            float above = RiverMapScreen.GuideAboveCanoeDp(true, guideWidth, canoeHeight, capiScale);
            Assert.That(above - belly, Is.GreaterThanOrEqualTo(roof + RiverMapScreen.GuideCanopyClearDp - 1e-3f), "la panza del guía, sobre la techumbre");
            Assert.That(above, Is.GreaterThanOrEqualTo(RiverMapScreen.GuideAboveDp), "nunca más abajo que sin toldo");
            Assert.That(above, Is.LessThan(RiverMapScreen.GuideAboveDp + 15f), "sin irse lejos de la canoa");

            Assert.That(RiverMapScreen.GuideAboveCanoeDp(false, guideWidth, canoeHeight, capiScale), Is.EqualTo(RiverMapScreen.GuideAboveDp), "sin toldo, donde siempre");
        }

        [Test]
        public void InTheWorldView_TheGuideRises_OverTheCanopy()
        {
            // En la vista Mundo (la canoa de 60 × 44 del Mapa v2) los 27 dp de siempre dejaban a Rosa sobre la techumbre: sube.
            float roof = CapiRigView.CanopyTopDp - (ProceduralArt.CapiCanoeDesignHeightDp * RiverMapScreen.CanoePivotY);
            float belly = RiverMapScreen.GuidePivotY * RiverMapScreen.GuideWorldDp * ProceduralArt.RosaHeightDp / ProceduralArt.RosaWidthDp;
            Assert.That(RiverMapScreen.GuideAboveDp - belly, Is.LessThan(roof), "sin el arreglo, el guía se posaba en el toldo");
            Assert.That(RiverMapScreen.GuideAboveCanoeDp(true, RiverMapScreen.GuideWorldDp, ProceduralArt.CapiCanoeDesignHeightDp, 1f),
                Is.GreaterThan(RiverMapScreen.GuideAboveDp));
        }
    }
}
