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
        public void FlotillaLeague_BucketsBy30WithoutPodiumRewards()
        {
            Assert.That(FlotillaLeagueRules.BucketId("2026-W48", 1, 0), Is.EqualTo("2026-W48#b1#0"));
            Assert.That(FlotillaLeagueRules.BucketId("2026-W48", 1, 29), Is.EqualTo("2026-W48#b1#0"));
            Assert.That(FlotillaLeagueRules.BucketId("2026-W48", 1, 30), Is.EqualTo("2026-W48#b1#1"));

            // Sin premio de podio (2026-11-29): nadie lo pagaba en el backend. Ni la función ni las cifras 500/300/150.
            Assert.That(typeof(FlotillaLeagueRules).GetMethod("PodiumRewardFor"), Is.Null);
            Assert.That(typeof(FlotillaLeagueRules).GetField("Rank1Seeds"), Is.Null);

            FlotillaOvertake ov = FlotillaLeagueRules.ComputeOvertake(6, 4, 90, 100);
            Assert.That(ov.Overtook, Is.True);
            Assert.That(ov.RanksGained, Is.EqualTo(2));
            Assert.That(ov.PointsToPodium, Is.EqualTo(11));
        }

        [Test]
        public void ProfileJson_RoundTripsDailyQuestsAndCrafts()
        {
            var clock = new AF.Platform.ManualClock(new DateTime(2026, 11, 28, 15, 0, 0, DateTimeKind.Utc), TimeSpan.FromHours(-5));
            AF.Save.Profile profile = Wallet.NewProfile(clock);
            profile.Wallet.Seeds = 5000;
            var store = new AF.Save.MemoryProfileStore(profile);
            var wallet = new Wallet(profile, store, clock);

            var crafts = new CraftService(profile, store, wallet);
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
