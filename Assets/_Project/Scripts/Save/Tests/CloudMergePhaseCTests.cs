#nullable enable
using System;
using AF.Platform;
using NUnit.Framework;

namespace AF.Save.Tests
{
    /// <summary>
    /// La fusión con la nube de lo que añade la Fase C (T9 Encargos de TiTino y T11 Artesanías) [P]: <c>daily_quests</c> con el
    /// mismo día («o» de lo cobrado y máximo del avance por posición) y con días distintos (gana el más reciente), y las Artesanías
    /// por unión con lo equipado conservado.
    /// </summary>
    public sealed class CloudMergePhaseCTests
    {
        private static readonly DateTime T0 = new DateTime(2026, 11, 28, 12, 0, 0, DateTimeKind.Utc);

        // El local gana por max_level (no por integridad: así se fusionan los campos).
        private static (Profile local, Profile cloud) Pair()
        {
            Profile local = Profile.CreateNew(new ManualClock(T0), 5);
            local.Progress.MaxLevel = 60;
            local.Progress.NextLevel = 61;
            Profile cloud = Profile.CreateNew(new ManualClock(T0), 5);
            cloud.Progress.MaxLevel = 50;
            cloud.Progress.NextLevel = 51;
            return (local, cloud);
        }

        private static DailyQuestsData Quests(string date, int mask, bool bonus, params int[] progress)
        {
            var q = new DailyQuestsData { DateLocal = date, ClaimedMask = mask, BonusClaimed = bonus, StartLevel = 50 };
            q.Progress.AddRange(progress);
            return q;
        }

        [Test]
        public void DailyQuests_SameDay_OrsTheClaims_AndTakesTheMaxByPosition()
        {
            (Profile local, Profile cloud) = Pair();
            local.DailyQuests = Quests("2026-11-28", 0b001, false, 5, 0, 1);
            cloud.DailyQuests = Quests("2026-11-28", 0b110, true, 2, 2, 0);

            CloudMergeResult r = CloudMerge.Resolve(local, cloud);
            Assert.That(r.Winner, Is.EqualTo(CloudMergeWinner.Local));
            DailyQuestsData m = r.Merged.DailyQuests!;
            Assert.That(m.DateLocal, Is.EqualTo("2026-11-28"));
            Assert.That(m.ClaimedMask, Is.EqualTo(0b111), "lo cobrado en un teléfono no se vuelve a cobrar en el otro");
            Assert.That(m.BonusClaimed, Is.True);
            Assert.That(m.Progress, Is.EqualTo(new[] { 5, 2, 1 }));
            Assert.That(r.CloudChanged, Is.True);
        }

        [Test]
        public void DailyQuests_DifferentDays_TheMostRecentWins()
        {
            (Profile local, Profile cloud) = Pair();
            local.DailyQuests = Quests("2026-11-27", 0b111, true, 9, 9, 9);
            cloud.DailyQuests = Quests("2026-11-28", 0b001, false, 1, 0, 0);
            DailyQuestsData m = CloudMerge.Resolve(local, cloud).Merged.DailyQuests!;
            Assert.That(m.DateLocal, Is.EqualTo("2026-11-28"), "aunque gane el local, el día de los Encargos es el más reciente");
            Assert.That(m.ClaimedMask, Is.EqualTo(0b001));
            Assert.That(m.BonusClaimed, Is.False);
            Assert.That(m.Progress, Is.EqualTo(new[] { 1, 0, 0 }));

            (Profile newer, Profile older) = Pair();
            newer.DailyQuests = Quests("2026-11-28", 0, false, 1, 1, 1);
            older.DailyQuests = Quests("2026-11-20", 0b111, true, 9, 9, 9);
            DailyQuestsData kept = CloudMerge.Resolve(newer, older).Merged.DailyQuests!;
            Assert.That(kept.DateLocal, Is.EqualTo("2026-11-28"));
            Assert.That(kept.Progress, Is.EqualTo(new[] { 1, 1, 1 }));
            Assert.That(kept.ClaimedMask, Is.EqualTo(0));

            (Profile none, Profile some) = Pair();
            some.DailyQuests = Quests("2026-11-28", 0b010, false, 0, 2, 0);
            Assert.That(CloudMerge.Resolve(none, some).Merged.DailyQuests!.ClaimedMask, Is.EqualTo(0b010), "sin registro en el ganador, el del otro");
        }

        [Test]
        public void Crafts_AreUnited_AndTheEquippedOnesKept()
        {
            (Profile local, Profile cloud) = Pair();
            local.Entitlements.Crafts.Add("lid_marajoara");
            local.Entitlements.SealLidEquipped = "lid_marajoara";
            cloud.Entitlements.Crafts.Add("canoe_firefly_lantern");
            cloud.Entitlements.Crafts.Add("lid_carved_wood");
            cloud.Entitlements.CanoeOrnamentEquipped = "canoe_firefly_lantern";
            cloud.Entitlements.SealLidEquipped = "lid_carved_wood";

            EntitlementsData m = CloudMerge.Resolve(local, cloud).Merged.Entitlements;
            Assert.That(m.Crafts, Is.EquivalentTo(new[] { "lid_marajoara", "canoe_firefly_lantern", "lid_carved_wood" }));
            Assert.That(m.SealLidEquipped, Is.EqualTo("lid_marajoara"), "lo del ganador");
            Assert.That(m.CanoeOrnamentEquipped, Is.EqualTo("canoe_firefly_lantern"), "el ganador no llevaba adorno: el del otro");
        }
    }
}
