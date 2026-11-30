#nullable enable
using System;
using System.Collections.Generic;
using AF.Economy;
using AF.Events;
using NUnit.Framework;

namespace AF.Tests.EditMode
{
    /// <summary>
    /// Artesanías (T11) por la cartera: la compra pasa por <see cref="Wallet.Apply"/> con <see cref="SeedSink.Craft"/>, así que
    /// salta <see cref="Wallet.Changed"/> (HUD y Mercado) y sale <c>SeedsSpent</c> (<c>spend_virtual_currency</c>, 08 §8.2), y el
    /// catálogo ya no vende los marcos de avatar, que no se podían poner (decisión del 2026-11-29).
    /// </summary>
    public sealed class CraftServiceTests
    {
        private const string Lantern = "canoe_firefly_lantern"; // 2.500

        [Test]
        public void TryBuy_GoesThroughTheWallet_FiresChangedAndSpendCraft()
        {
            var fx = new EconomyFixture(seeds: 3000);
            var bus = new EventBus();
            var spent = new List<string>();
            bus.Subscribe<SeedsSpent>(e => spent.Add(e.ItemName + ":" + e.Value + ":" + e.Balance));
            fx.Wallet.Events = bus;
            var changes = new List<TransactionResult>();
            fx.Wallet.Changed += r => changes.Add(r);
            var crafts = new CraftService(fx.Profile, fx.Store, fx.Wallet);

            Assert.That(crafts.TryBuy(Lantern), Is.True);

            Assert.That(fx.Wallet.Seeds, Is.EqualTo(500));
            Assert.That(changes.Count, Is.EqualTo(1), "Wallet.Changed: el HUD y el Mercado se enteran");
            Assert.That(changes[0].SeedsDelta, Is.EqualTo(-2500));
            Assert.That(changes[0].Transaction.Sink, Is.EqualTo(SeedSink.Craft));
            Assert.That(spent, Is.EqualTo(new[] { "craft:2500:500" }), "spend_virtual_currency con item_name = craft");
            Assert.That(crafts.IsOwned(Lantern), Is.True);
            Assert.That(crafts.IsEquipped(Lantern), Is.True, "se equipa al comprarlo");
            Assert.That(fx.Store.SaveCount, Is.EqualTo(1), "una sola escritura: el cobro y el artículo juntos");
            StringAssert.Contains(Lantern, fx.Store.Json, "el artículo va en la misma escritura que el cobro");
        }

        [Test]
        public void TryBuy_WithoutSeedsOrTwice_ChangesNothing()
        {
            var fx = new EconomyFixture(seeds: 2499);
            var changes = 0;
            fx.Wallet.Changed += _ => changes++;
            var crafts = new CraftService(fx.Profile, fx.Store, fx.Wallet);

            Assert.That(crafts.TryBuy(Lantern), Is.False, "falta 1 semilla");
            Assert.That(fx.Wallet.Seeds, Is.EqualTo(2499));
            Assert.That(crafts.IsOwned(Lantern), Is.False);
            Assert.That(crafts.EquippedFor(CraftCategory.CanoeOrnament), Is.Null);

            fx.Profile.Wallet.Seeds = 10000;
            Assert.That(crafts.TryBuy(Lantern), Is.True);
            Assert.That(crafts.TryBuy(Lantern), Is.False, "no se compra dos veces");
            Assert.That(crafts.TryBuy("no_existe"), Is.False);
            Assert.That(fx.Wallet.Seeds, Is.EqualTo(7500));
            Assert.That(changes, Is.EqualTo(1));
        }

        [Test]
        public void Craft_IsASinkWithItsOwnPrice_NotA08_9Price()
        {
            Assert.That(SeedSink.Craft.ToId(), Is.EqualTo("craft"));
            Assert.Throws<ArgumentException>(() => Transaction.Buy(SeedSink.Craft));
            Assert.Throws<ArgumentException>(() => EconomyConfig.Defaults.SeedPrice(SeedSink.Craft));
            Assert.Throws<ArgumentOutOfRangeException>(() => Transaction.Craft(0));
        }

        [Test]
        public void Catalog_NoLongerSellsAvatarFrames()
        {
            Assert.That(CraftCatalog.TryGet("frame_gold_river", out _), Is.False);
            Assert.That(CraftCatalog.TryGet("frame_emerald_canopy", out _), Is.False);
            for (int i = 0; i < CraftCatalog.All.Count; i++)
            {
                StringAssert.DoesNotStartWith("frame_", CraftCatalog.All[i].Id);
            }

            Assert.That(CraftCatalog.All.Count, Is.EqualTo(6));
            Assert.That(CraftCatalog.CountOwned(new[] { Lantern, "frame_gold_river", "lid_marajoara", "raro" }), Is.EqualTo(2),
                "el Cuaderno de Expedición solo cuenta lo que se vende");
        }

        [Test]
        public void TryBuy_NeverTouchesTheAvatarFrames()
        {
            var fx = new EconomyFixture(seeds: 50000);
            var crafts = new CraftService(fx.Profile, fx.Store, fx.Wallet);
            for (int i = 0; i < CraftCatalog.All.Count; i++)
            {
                Assert.That(crafts.TryBuy(CraftCatalog.All[i].Id), Is.True, CraftCatalog.All[i].Id);
            }

            Assert.That(fx.Profile.Entitlements.Frames, Is.Empty, "ni «Tu avatar» ni la Bitácora reciben ids de Artesanías");
            Assert.That(fx.Wallet.Seeds, Is.EqualTo(50000 - 24500), "los 6 artículos suman 24.500");
        }
    }
}
