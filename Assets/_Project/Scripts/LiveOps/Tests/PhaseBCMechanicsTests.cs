#nullable enable
using System;
using AF.Economy;
using AF.LiveOps;
using NUnit.Framework;

namespace AF.LiveOps.Tests
{
    public sealed class PhaseBCMechanicsTests
    {
        [Test]
        public void DailyChallengeBonus_ActivatesOnWeekendOrFromLevel100WhenEnabled()
        {
            var cfg = DailyChallengeConfig.Defaults;
            var saturday = new DateTime(2026, 11, 28); // Saturday
            var wednesday = new DateTime(2026, 11, 25); // Wednesday

            cfg.UiMurkyBonusEnabled = false;
            Assert.That(DailyChallengeBonus.IsBonusActive(cfg, saturday, 150), Is.False);
            Assert.That(DailyChallengeBonus.EffectiveRewardSeeds(cfg, saturday, 150), Is.EqualTo(60));

            cfg.UiMurkyBonusEnabled = true;
            Assert.That(DailyChallengeBonus.IsBonusActive(cfg, saturday, 20), Is.True);
            Assert.That(DailyChallengeBonus.EffectiveRewardSeeds(cfg, saturday, 20), Is.EqualTo(120));
            Assert.That(DailyChallengeBonus.IsBonusActive(cfg, wednesday, 20), Is.False);
            Assert.That(DailyChallengeBonus.IsBonusActive(cfg, wednesday, 100), Is.True);
            Assert.That(DailyChallengeBonus.EffectiveRewardSeeds(cfg, wednesday, 100), Is.EqualTo(120));
        }

        [Test]
        public void DailyQuests_ProgressClaimAndBonusBagAreDeterministicAndIdempotent()
        {
            const string day = "2026-11-28";
            DailyQuestDef[] defs = DailyQuestRules.Generate(day, 50);
            Assert.That(defs.Length, Is.EqualTo(3));

            var rec = new DailyQuestRecord();
            for (int i = 0; i < 3; i++)
            {
                DailyQuestRules.Record(rec, day, 50, defs[i].Kind, defs[i].Target);
                int seeds = DailyQuestRules.TryClaimQuest(rec, day, 50, i);
                Assert.That(seeds, Is.EqualTo(DailyQuestRules.QuestRewardSeeds));
                Assert.That(DailyQuestRules.TryClaimQuest(rec, day, 50, i), Is.EqualTo(0), "idempotente");
            }

            StockDelta bag = DailyQuestRules.TryClaimBonus(rec, day);
            Assert.That(bag.IsZero, Is.False);
            Assert.That(DailyQuestRules.TryClaimBonus(rec, day).IsZero, Is.True, "bolsita una sola vez al día");
        }

        [Test]
        public void FlotillaLeague_BucketsBy30AndPaysPodiumRewards()
        {
            Assert.That(FlotillaLeagueRules.BucketId("2026-W48", 1, 0), Is.EqualTo("2026-W48#b1#0"));
            Assert.That(FlotillaLeagueRules.BucketId("2026-W48", 1, 29), Is.EqualTo("2026-W48#b1#0"));
            Assert.That(FlotillaLeagueRules.BucketId("2026-W48", 1, 30), Is.EqualTo("2026-W48#b1#1"));

            Assert.That(FlotillaLeagueRules.PodiumRewardFor(1).Seeds, Is.EqualTo(500));
            Assert.That(FlotillaLeagueRules.PodiumRewardFor(1).Badge, Is.EqualTo(FlotillaBadge.Gold));
            Assert.That(FlotillaLeagueRules.PodiumRewardFor(2).Seeds, Is.EqualTo(300));
            Assert.That(FlotillaLeagueRules.PodiumRewardFor(3).Seeds, Is.EqualTo(150));
            Assert.That(FlotillaLeagueRules.PodiumRewardFor(4).HasReward, Is.False);

            FlotillaOvertake ov = FlotillaLeagueRules.ComputeOvertake(6, 4, 90, 100);
            Assert.That(ov.Overtook, Is.True);
            Assert.That(ov.RanksGained, Is.EqualTo(2));
            Assert.That(ov.PointsToPodium, Is.EqualTo(11));
        }

        [Test]
        public void CraftCatalog_PurchasesAreIdempotentAndRespectSeedBalance()
        {
            var owned = new System.Collections.Generic.HashSet<string>();
            Assert.That(CraftCatalog.TryPurchase(2000, owned, "canoe_firefly_lantern", out int left), Is.False);
            Assert.That(left, Is.EqualTo(2000));

            Assert.That(CraftCatalog.TryPurchase(3000, owned, "canoe_firefly_lantern", out left), Is.True);
            Assert.That(left, Is.EqualTo(500));
            Assert.That(owned.Contains("canoe_firefly_lantern"), Is.True);

            Assert.That(CraftCatalog.TryPurchase(5000, owned, "canoe_firefly_lantern", out left), Is.False, "no se compra dos veces");
            Assert.That(left, Is.EqualTo(5000));
        }

        [Test]
        public void ProfileJson_RoundTripsDailyQuestsAndCrafts()
        {
            var clock = new AF.Platform.ManualClock(new DateTime(2026, 11, 28, 15, 0, 0, DateTimeKind.Utc), TimeSpan.FromHours(-5));
            AF.Save.Profile profile = Wallet.NewProfile(clock);
            profile.Wallet.Seeds = 5000;
            var store = new AF.Save.MemoryProfileStore(profile);
            var wallet = new Wallet(profile, store, clock);

            var crafts = new CraftService(profile, store);
            Assert.That(crafts.TryBuy("canoe_firefly_lantern"), Is.True);
            Assert.That(crafts.IsOwned("canoe_firefly_lantern"), Is.True);
            Assert.That(crafts.IsEquipped("canoe_firefly_lantern"), Is.True);
            Assert.That(profile.Wallet.Seeds, Is.EqualTo(2500));

            var quests = new DailyQuestService(profile, store, wallet, clock);
            DailyQuestSnapshot before = quests.Peek(50);
            Assert.That(quests.Record(50, before.Quests[0].Kind, before.Quests[0].Target), Is.True);
            Assert.That(quests.TryClaimQuest(50, 0), Is.EqualTo(DailyQuestRules.QuestRewardSeeds));

            string json = AF.Save.ProfileJson.Serialize(profile);
            AF.Save.Profile loaded = AF.Save.ProfileJson.Deserialize(json);
            Assert.That(loaded.Entitlements.Crafts, Contains.Item("canoe_firefly_lantern"));
            Assert.That(loaded.Entitlements.CanoeOrnamentEquipped, Is.EqualTo("canoe_firefly_lantern"));
            Assert.That(loaded.DailyQuests, Is.Not.Null);
            Assert.That(loaded.DailyQuests!.ClaimedMask, Is.EqualTo(1));
        }
    }
}
