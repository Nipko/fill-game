#nullable enable
using System;
using AF.Core.Rules;
using AF.Core.Session;
using AF.Economy;
using AF.Platform;
using AF.Save;
using NUnit.Framework;

namespace AF.LiveOps.Tests
{
    /// <summary>
    /// Encargos de TiTino (T9 [P]): cada tipo avanza desde su señal (vertido, sello, victoria y victoria sin comodines), el día
    /// más reciente manda con el reloj hacia atrás, el tramo se fija al empezar el día, el avance de un vertido no guarda nunca y el
    /// resto solo al completar un encargo, un guardado propio que falla no lanza, los cobros entran con
    /// <see cref="SeedSource.Quest"/> y <c>progress</c> se lee por posición.
    /// </summary>
    public sealed class DailyQuestTests
    {
        private static readonly DateTime Noon = new DateTime(2026, 11, 28, 17, 0, 0, DateTimeKind.Utc);

        private sealed class Rig
        {
            public Rig(DateTime utc, int maxLevel = 50)
            {
                Clock = new ManualClock(utc, TimeSpan.FromHours(-5));
                Profile = Wallet.NewProfile(Clock);
                Profile.Progress.MaxLevel = maxLevel;
                Store = new MemoryProfileStore(Profile);
                Wallet = new Wallet(Profile, Store, Clock);
                Service = new DailyQuestService(Profile, Store, Wallet, Clock);
            }

            public ManualClock Clock { get; }
            public Profile Profile { get; }
            public MemoryProfileStore Store { get; }
            public Wallet Wallet { get; }
            public DailyQuestService Service { get; }
            public int MaxLevel => Profile.Progress.MaxLevel;
        }

        // Un mediodía (UTC-5) cuyo encargo de la posición index es kind con el tramo de maxLevel.
        private static DateTime DayWith(int index, DailyQuestKind kind, int maxLevel)
        {
            for (int d = 0; d < 200; d++)
            {
                DateTime utc = Noon.AddDays(d);
                string key = new ManualClock(utc, TimeSpan.FromHours(-5)).LocalDateKey();
                if (DailyQuestRules.Def(key, maxLevel, index).Kind == kind)
                {
                    return utc;
                }
            }

            throw new InvalidOperationException("sin día con " + kind);
        }

        private static int IndexOf(DailyQuestSnapshot s, DailyQuestKind kind)
        {
            for (int i = 0; i < s.Quests.Length; i++)
            {
                if (s.Quests[i].Kind == kind)
                {
                    return i;
                }
            }

            return -1;
        }

        [Test]
        public void MakePours_AdvancesWithEveryPour()
        {
            var rig = new Rig(DayWith(0, DailyQuestKind.MakePours, 50));
            Assert.That(rig.Service.RecordPour(rig.MaxLevel, 0), Is.True);
            Assert.That(rig.Service.RecordPour(rig.MaxLevel, 0), Is.True);
            DailyQuestSnapshot s = rig.Service.Peek(rig.MaxLevel);
            Assert.That(s.Progress[IndexOf(s, DailyQuestKind.MakePours)], Is.EqualTo(2));
        }

        [Test]
        public void SealCuias_AdvancesWithTheSealsOfEachPour()
        {
            var rig = new Rig(DayWith(0, DailyQuestKind.SealCuias, 50));
            rig.Service.RecordPour(rig.MaxLevel, 0);
            rig.Service.RecordPour(rig.MaxLevel, 2); // un vertido que sella dos (punto fijo de R10)
            rig.Service.RecordPour(rig.MaxLevel, 1);
            DailyQuestSnapshot s = rig.Service.Peek(rig.MaxLevel);
            Assert.That(s.Progress[IndexOf(s, DailyQuestKind.SealCuias)], Is.EqualTo(3));
        }

        [Test]
        public void SealsIn_CountsTheReceiverWithoutStageDetail()
        {
            var pour = new Pour(0, 1, 1);
            Assert.That(DailyQuestRules.SealsIn(new PourResult(pour, true, LevelStatus.Playing)), Is.EqualTo(1));
            Assert.That(DailyQuestRules.SealsIn(new PourResult(pour, false, LevelStatus.Playing)), Is.EqualTo(0));
        }

        [Test]
        public void WinLevels_AdvancesWithEveryCampaignWin()
        {
            var rig = new Rig(Noon);
            rig.Service.RecordCampaignWin(rig.MaxLevel, false);
            rig.Service.RecordCampaignWin(rig.MaxLevel, true);
            DailyQuestSnapshot s = rig.Service.Peek(rig.MaxLevel);
            Assert.That(s.Progress[IndexOf(s, DailyQuestKind.WinLevels)], Is.EqualTo(2));
        }

        [Test]
        public void CleanWin_OnlyWithAWinWithoutBoosters()
        {
            var rig = new Rig(DayWith(2, DailyQuestKind.CleanWin, 50));
            int i = IndexOf(rig.Service.Peek(rig.MaxLevel), DailyQuestKind.CleanWin);
            rig.Service.RecordCampaignWin(rig.MaxLevel, false);
            Assert.That(rig.Service.Peek(rig.MaxLevel).Progress[i], Is.EqualTo(0), "con comodines no cuenta");
            rig.Service.RecordCampaignWin(rig.MaxLevel, true);
            Assert.That(rig.Service.Peek(rig.MaxLevel).IsComplete(i), Is.True);
        }

        [Test]
        public void ClockBack_KeepsTheMostRecentDay_AndNeverPaysTwice()
        {
            var rig = new Rig(Noon);
            DailyQuestSnapshot a = rig.Service.Peek(rig.MaxLevel);
            rig.Clock.Advance(TimeSpan.FromDays(1)); // B
            string dayB = rig.Clock.LocalDateKey();
            DailyQuestSnapshot b = rig.Service.Peek(rig.MaxLevel);
            for (int q = 0; q < 3; q++)
            {
                rig.Service.Record(rig.MaxLevel, b.Quests[q].Kind, b.Quests[q].Target);
            }

            int paid = 0;
            for (int q = 0; q < 3; q++)
            {
                paid += rig.Service.TryClaimQuest(rig.MaxLevel, q);
            }

            Assert.That(paid, Is.EqualTo(3 * DailyQuestRules.QuestRewardSeeds));
            Assert.That(rig.Service.TryClaimBonus().IsZero, Is.False);
            int seeds = rig.Profile.Wallet.Seeds;

            rig.Clock.Advance(TimeSpan.FromDays(-1)); // A otra vez
            DailyQuestSnapshot back = rig.Service.Peek(rig.MaxLevel);
            Assert.That(back.DateLocal, Is.EqualTo(dayB), "se queda el día más reciente, no vuelve el de A");
            Assert.That(back.DateLocal, Is.Not.EqualTo(a.DateLocal));
            Assert.That(back.ClaimedMask, Is.EqualTo(DailyQuestRules.AllClaimedMask));
            for (int q = 0; q < 3; q++)
            {
                Assert.That(rig.Service.TryClaimQuest(rig.MaxLevel, q), Is.EqualTo(0));
                rig.Service.Record(rig.MaxLevel, back.Quests[q].Kind, 99);
            }

            Assert.That(rig.Service.TryClaimBonus().IsZero, Is.True, "ni Bolsita nueva");
            Assert.That(rig.Profile.DailyQuests!.DateLocal, Is.EqualTo(dayB));
            Assert.That(rig.Profile.Wallet.Seeds, Is.EqualTo(seeds));

            rig.Clock.Advance(TimeSpan.FromDays(2)); // C, posterior: un día nuevo
            Assert.That(rig.Service.Peek(rig.MaxLevel).ClaimedMask, Is.EqualTo(0));
        }

        [Test]
        public void TheDaysQuests_AreFixedWithTheLevelTheDayStartedWith()
        {
            // Un día en que el encargo 2 cambia con el tramo (CleanWin por debajo del 10, el Reto desde el 10).
            var rig = new Rig(DayWith(2, DailyQuestKind.PlayDailyChallenge, 50), maxLevel: 5);
            DailyQuestSnapshot start = rig.Service.Peek(rig.MaxLevel);
            rig.Service.RecordPour(rig.MaxLevel, 1); // empieza el día con el 5
            rig.Profile.Progress.MaxLevel = 60; // sube de tramo a mitad del día
            DailyQuestSnapshot later = rig.Service.Peek(rig.MaxLevel);
            for (int q = 0; q < 3; q++)
            {
                Assert.That(later.Quests[q].Kind, Is.EqualTo(start.Quests[q].Kind));
                Assert.That(later.Quests[q].Target, Is.EqualTo(start.Quests[q].Target));
            }

            Assert.That(start.Quests[2].Kind, Is.EqualTo(DailyQuestKind.CleanWin));
            Assert.That(rig.Profile.DailyQuests!.StartLevel, Is.EqualTo(5));
            rig.Clock.Advance(TimeSpan.FromDays(1));
            Assert.That(rig.Service.Peek(rig.MaxLevel).Quests[1].Target, Is.EqualTo(3), "el día siguiente, con el tramo nuevo");
        }

        [Test]
        public void PourProgress_NeverSaves_EvenWhenItCompletesAQuest()
        {
            // RecordPour va en mitad del vertido, fuera del lote: el guardado del nivel que lo sigue lleva el perfil entero (02 R8).
            var rig = new Rig(DayWith(0, DailyQuestKind.MakePours, 50));
            int before = rig.Store.SaveCount;
            DailyQuestSnapshot s = rig.Service.Peek(rig.MaxLevel);
            int index = IndexOf(s, DailyQuestKind.MakePours);
            int target = s.Quests[index].Target;
            for (int n = 0; n < target; n++)
            {
                rig.Service.RecordPour(rig.MaxLevel, 0);
            }

            Assert.That(rig.Store.SaveCount, Is.EqualTo(before), "ni al completar el encargo");
            Assert.That(rig.Service.Saves, Is.EqualTo(0));
            Assert.That(rig.Profile.DailyQuests!.Progress[index], Is.EqualTo(target), "pero ya está en el perfil");

            rig.Store.Save(rig.Profile); // el guardado del nivel (PersistState) guarda el perfil entero
            Profile back = ProfileJson.Deserialize(rig.Store.Json!);
            Assert.That(back.DailyQuests!.Progress[index], Is.EqualTo(target), "y lleva el avance");
        }

        [Test]
        public void OtherProgress_SavesWhenAQuestIsCompleted()
        {
            var rig = new Rig(Noon);
            int before = rig.Store.SaveCount;
            DailyQuestSnapshot s = rig.Service.Peek(rig.MaxLevel);
            int index = IndexOf(s, DailyQuestKind.WinLevels);
            rig.Service.Record(rig.MaxLevel, DailyQuestKind.WinLevels, s.Quests[index].Target - 1);
            Assert.That(rig.Store.SaveCount, Is.EqualTo(before));
            rig.Service.Record(rig.MaxLevel, DailyQuestKind.WinLevels, 1);
            Assert.That(rig.Store.SaveCount, Is.EqualTo(before + 1), "completar un encargo sí guarda");
            Assert.That(rig.Service.Saves, Is.EqualTo(1));
            Assert.That(rig.Service.PendingSave, Is.False);
        }

        [Test]
        public void OwnSaves_ThatFail_KeepTheChangeInMemory_AndNeverThrow()
        {
            var clock = new ManualClock(Noon, TimeSpan.FromHours(-5));
            Profile profile = Wallet.NewProfile(clock);
            profile.Progress.MaxLevel = 50;
            var store = new ThrowingProfileStore();
            var wallet = new Wallet(profile, store, clock);
            var service = new DailyQuestService(profile, store, wallet, clock);
            DailyQuestSnapshot s = service.Peek(50);
            int index = IndexOf(s, DailyQuestKind.WinLevels);
            int seeds = profile.Wallet.Seeds;
            foreach (Exception error in new Exception[]
            {
                new System.IO.IOException("disco lleno (test)"), new UnauthorizedAccessException("sin permiso (test)"),
                new InvalidOperationException("perfil más nuevo (test)"),
            })
            {
                store.Error = error;
                Assert.DoesNotThrow(() => service.Record(50, DailyQuestKind.WinLevels, 1));
                Assert.That(service.PendingSave, Is.EqualTo(profile.DailyQuests!.Progress[index] >= s.Quests[index].Target));
            }

            Assert.That(profile.DailyQuests!.Progress[index], Is.EqualTo(3), "el avance sigue en memoria");
            store.Error = new System.IO.IOException("disco lleno (test)");
            int paid = 0;
            Assert.DoesNotThrow(() => paid = service.TryClaimQuest(50, index));
            Assert.That(paid, Is.EqualTo(DailyQuestRules.QuestRewardSeeds));
            Assert.That(service.PendingSave, Is.True);
            Assert.That(profile.Wallet.Seeds, Is.EqualTo(seeds + paid), "el cobro sigue en memoria");
            Assert.That(service.Peek(50).IsClaimed(index), Is.True);

            store.Error = null;
            Assert.That(service.TryClaimQuest(50, index), Is.EqualTo(0), "ni dos veces");
        }

        private sealed class ThrowingProfileStore : IProfileStore
        {
            public Exception? Error { get; set; }

            public ProfileLoadResult Load()
            {
                return new ProfileLoadResult(ProfileLoadStatus.NotFound, null);
            }

            public void Save(Profile profile)
            {
                if (Error != null)
                {
                    throw Error;
                }
            }

            public void Delete()
            {
            }
        }

        [Test]
        public void Claims_EarnWithTheQuestSource()
        {
            var rig = new Rig(Noon);
            SeedSource? source = null;
            rig.Wallet.Changed += r => source = r.Transaction.Source;
            DailyQuestSnapshot s = rig.Service.Peek(rig.MaxLevel);
            rig.Service.Record(rig.MaxLevel, s.Quests[1].Kind, s.Quests[1].Target);
            Assert.That(rig.Service.TryClaimQuest(rig.MaxLevel, 1), Is.EqualTo(DailyQuestRules.QuestRewardSeeds));
            Assert.That(source, Is.EqualTo(SeedSource.Quest));
            Assert.That(SeedSource.Quest.ToId(), Is.EqualTo("event"), "08 §8.2 no tiene un source propio para los Encargos");
        }

        [Test]
        public void Progress_RoundTripsByPosition_WithRepeatedValues()
        {
            Profile p = Wallet.NewProfile(new ManualClock(Noon));
            var data = new DailyQuestsData { DateLocal = "2026-11-28", ClaimedMask = 0b001, StartLevel = 42 };
            data.Progress.Add(0);
            data.Progress.Add(0);
            data.Progress.Add(1);
            p.DailyQuests = data;

            Profile back = ProfileJson.Deserialize(ProfileJson.Serialize(p));
            Assert.That(back.DailyQuests!.Progress, Is.EqualTo(new[] { 0, 0, 1 }));
            Assert.That(back.DailyQuests.StartLevel, Is.EqualTo(42));
            Assert.That(back.DailyQuests.ClaimedMask, Is.EqualTo(1));

            Profile shortList = ProfileJson.Deserialize(
                "{\"profile_schema\": 3, \"daily_quests\": {\"date_local\": \"2026-11-28\", \"progress\": [2, \"x\"], \"claimed_mask\": 0, \"bonus_claimed\": false}}");
            Assert.That(shortList.DailyQuests!.Progress, Is.EqualTo(new[] { 2, 0, 0 }), "lo que falta o no es un entero, 0");
            Assert.That(shortList.DailyQuests.StartLevel, Is.EqualTo(-1), "sin start_level: sin tramo fijado");

            Profile longList = ProfileJson.Deserialize(
                "{\"profile_schema\": 3, \"daily_quests\": {\"date_local\": \"2026-11-28\", \"progress\": [3, 3, 3, 3]}}");
            Assert.That(longList.DailyQuests!.Progress, Is.EqualTo(new[] { 3, 3, 3 }));
        }
    }
}
