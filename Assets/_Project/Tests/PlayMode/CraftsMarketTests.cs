#nullable enable
using System.Collections;
using AF.Economy;
using AF.GameFlow;
using AF.Localization;
using AF.Save;
using AF.UI;
using NUnit.Framework;
using UnityEngine.TestTools;

namespace AF.Tests.PlayMode
{
    /// <summary>
    /// Artesanías sobre el Mercado (T11), con lo que dejó la prueba de la 1.2.0 en el teléfono (2026-11-30):
    /// <list type="bullet">
    /// <item>observación 5: sin saldo, el precio en gris responde como los demás grises (D-061; observación 6 de la jornada 5): no
    /// cobra y late «Te faltan {n} semillas» bajo el saldo; antes, un toque mudo;</item>
    /// <item>observación 6: la píldora de semillas del Mercado dice el saldo de ahora tras comprar una artesanía, sin cerrar y abrir
    /// el Mercado.</item>
    /// </list>
    /// </summary>
    public sealed class CraftsMarketTests
    {
        [SetUp]
        public void SetUp()
        {
            FunnelSetup.Hooks();
        }

        [TearDown]
        public void TearDown()
        {
            if (GameBootstrap.Current != null)
            {
                GameBootstrap.Current.enabled = false;
            }

            LaunchOptions.Reset();
        }

        private static IEnumerator OpenCrafts(int seeds)
        {
            Profile profile = SettingsScreenTests.ProfileAt(26);
            profile.Wallet.Seeds = seeds;
            yield return PlayModeHelpers.LoadApp(new MemoryProfileStore(profile));
            GameBootstrap boot = GameBootstrap.Current!;
            Assert.That(boot.App!.Screen, Is.EqualTo(AppScreen.Lobby));
            boot.TickMarket(16f);
            Assert.That(boot.OpenMarket(MarketTab.Seeds), Is.True);
            boot.OpenCrafts();
            Assert.That(boot.CraftsPanel!.Visible, Is.True);
        }

        [UnityTest]
        public IEnumerator WithoutSeeds_TheGrayPrice_Responds_WithTheMissingSeeds_AndChargesNothing()
        {
            yield return OpenCrafts(2000);
            GameBootstrap boot = GameBootstrap.Current!;
            CraftsPanel panel = boot.CraftsPanel!;
            Assert.That(CraftCatalog.All[0].Id, Is.EqualTo("canoe_firefly_lantern"), "condición: la primera fila cuesta 2.500");
            var button = panel.RowActionButton(0);
            Assert.That(button.GetComponent<ReliefButton>().Interactable, Is.False, "sin saldo, con el aspecto gris");
            Assert.That(button.IsInteractable(), Is.True, "gris, pero el toque llega");
            Assert.That(panel.RowMissingSeeds(0), Is.EqualTo(500));
            Assert.That(panel.MissingNote.gameObject.activeSelf, Is.False, "sin aviso hasta el toque");

            button.onClick.Invoke();
            Assert.That(panel.MissingNote.gameObject.activeSelf, Is.True);
            Assert.That(panel.MissingNote.text, Is.EqualTo(UiText.MissingSeeds(500)), "«Te faltan 500 semillas»");
            Assert.That(panel.MissingPulse.Running, Is.True, "late, como «Llenar canoas» en gris");
            Assert.That(boot.Wallet!.Seeds, Is.EqualTo(2000), "no cobra");
            Assert.That(boot.CraftService!.IsOwned("canoe_firefly_lantern"), Is.False);
            Assert.That(panel.Visible, Is.True);

            for (int ms = 0; ms <= NotePulse.DurationMs + 100; ms += 16)
            {
                boot.TickMarket(16f);
            }

            Assert.That(panel.MissingPulse.Running, Is.False, "el Mercado la hace avanzar y vuelve a reposo");
            Assert.That(panel.MissingPulse.ScaleNow, Is.EqualTo(1f));

            // Al cerrar y volver a abrir, sin el aviso de la vez anterior.
            boot.CloseCrafts();
            boot.OpenCrafts();
            Assert.That(panel.MissingNote.gameObject.activeSelf, Is.False);
        }

        [UnityTest]
        public IEnumerator WithSeeds_ThePriceBuys_AndTheMarketPill_ShowsTheNewBalance_OnReturn()
        {
            yield return OpenCrafts(30000);
            GameBootstrap boot = GameBootstrap.Current!;
            MarketScreen market = boot.Market!;
            CraftsPanel panel = boot.CraftsPanel!;
            Assert.That(market.SeedsText, Is.EqualTo(Loc.Number(30000)));
            Assert.That(panel.RowMissingSeeds(0), Is.EqualTo(0));
            Assert.That(panel.RowActionButton(0).GetComponent<ReliefButton>().Interactable, Is.True);

            panel.RowActionButton(0).onClick.Invoke();
            Assert.That(boot.Wallet!.Seeds, Is.EqualTo(27500), "cobra los 2.500 justos");
            Assert.That(panel.MissingNote.gameObject.activeSelf, Is.False, "con saldo, sin aviso");
            Assert.That(market.SeedsText, Is.EqualTo(Loc.Number(27500)), "el Mercado de debajo ya dice el saldo de ahora");

            // Atrás cierra Artesanías y el Mercado sigue con el saldo de ahora (antes, 30.000 hasta cerrarlo y abrirlo).
            Assert.That(boot.PressAndroidBack(), Is.True);
            Assert.That(panel.Visible, Is.False);
            Assert.That(market.Visible, Is.True);
            Assert.That(market.SeedsText, Is.EqualTo(Loc.Number(27500)));
        }
    }
}
