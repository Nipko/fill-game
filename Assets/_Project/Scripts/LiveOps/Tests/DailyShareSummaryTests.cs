#nullable enable
using System;
using AF.Platform;
using AF.Save;
using NUnit.Framework;

namespace AF.LiveOps.Tests
{
    /// <summary>
    /// Lo que comparte «Compartir» del Reto (D-070): se guarda al ganar en el registro (bloque <c>share</c> [P]) con los
    /// vertidos, las ayudas del intento (que se guardan con la partida para sobrevivir a reanudar), la racha y los tintes, y se lee
    /// igual al reabrir el día sellado. Lectura tolerante del bloque en el perfil.
    /// </summary>
    public sealed class DailyShareSummaryTests
    {
        [Test]
        public void ClaimWin_SavesWhatTheShareSays()
        {
            var f = new DailyFixture();
            DailyPlayInProgress play = f.Service.Start(DailyFixture.MaxLevel);
            f.Service.CountAid();
            f.Service.CountAid();
            Assert.That(f.Store.Persisted.InProgress!.Aids, Is.EqualTo(2), "cada ayuda se guarda ya");

            Assert.That(f.Service.ClaimWin(14, new[] { 3, 1, 3, 0, 7 }), Is.EqualTo(ClaimOutcome.Confirmed));

            DailyShareSummary share = f.Store.Persisted.LastShare!;
            Assert.That(share, Is.Not.Null);
            Assert.That(share.DateKey, Is.EqualTo(play.DateKey));
            Assert.That(share.Band, Is.EqualTo(play.Band));
            Assert.That(share.Pours, Is.EqualTo(14));
            Assert.That(share.Aids, Is.EqualTo(2));
            Assert.That(share.StreakDays, Is.EqualTo(1), "la racha tras el cobro");
            Assert.That(share.Tints, Is.EqualTo(new[] { 3, 1, 7 }), "distintos, en orden, sin 0");
            Assert.That(f.Store.Persisted.InProgress, Is.Null, "la partida se cerró igual");
        }

        [Test]
        public void ShareFor_OnlyTheWonDay()
        {
            var f = new DailyFixture();
            Assert.That(f.Service.ShareFor(f.Today), Is.Null, "sin victoria");
            f.Service.Start(DailyFixture.MaxLevel);
            f.Service.ClaimWin(9, null);
            Assert.That(f.Service.ShareFor(f.Today), Is.Not.Null);
            Assert.That(f.Service.ShareFor(f.Today)!.Aids, Is.EqualTo(0));
            Assert.That(f.Service.ShareFor("2026-01-01"), Is.Null, "otro día");
            Assert.That(f.Service.ShareFor(null), Is.Null);
        }

        [Test]
        public void Retry_ResetsTheAids_AndWithoutAGameNothingChanges()
        {
            var f = new DailyFixture();
            f.Service.CountAid();
            f.Service.ResetAids();
            Assert.That(f.Store.Persisted.InProgress, Is.Null, "sin partida no hay nada que contar");

            f.Service.Start(DailyFixture.MaxLevel);
            f.Service.CountAid();
            f.Service.ResetAids();
            Assert.That(f.Store.Persisted.InProgress!.Aids, Is.EqualTo(0));
        }

        [Test]
        public void Replay_OfAWonDay_UpdatesTheShare_WithoutAReward()
        {
            var f = new DailyFixture();
            f.Service.Start(DailyFixture.MaxLevel);
            f.Service.ClaimWin(20, new[] { 1 });
            f.Service.Start(DailyFixture.MaxLevel);
            Assert.That(f.Service.ClaimWin(12, new[] { 1 }), Is.EqualTo(ClaimOutcome.NoReward));
            Assert.That(f.Service.ShareFor(f.Today)!.Pours, Is.EqualTo(12), "la última victoria");
            Assert.That(f.Service.ShareFor(f.Today)!.StreakDays, Is.EqualTo(1));
        }

        [Test]
        public void Profile_RoundTripsTheShareAndTheAids()
        {
            var record = new DailyChallengeRecord
            {
                InProgress = new DailyPlayInProgress { DateKey = "2026-10-20", Band = 1, BoardId = "d1_n0002", Aids = 3 },
                LastShare = new DailyShareSummary { DateKey = "2026-10-19", Band = 2, Pours = 14, Aids = 1, StreakDays = 5 },
            };
            record.LastShare.Tints.AddRange(new[] { 4, 2 });
            Profile profile = NewProfile();
            profile.DailyChallenge = ProfileDailyChallengeStore.ToData(record);

            string json = ProfileJson.Serialize(profile);
            StringAssert.Contains("\"share\"", json);
            DailyChallengeRecord back = ProfileDailyChallengeStore.FromData(ProfileJson.Deserialize(json).DailyChallenge);
            Assert.That(back.InProgress!.Aids, Is.EqualTo(3));
            Assert.That(back.LastShare!.DateKey, Is.EqualTo("2026-10-19"));
            Assert.That(back.LastShare.Band, Is.EqualTo(2));
            Assert.That(back.LastShare.Pours, Is.EqualTo(14));
            Assert.That(back.LastShare.Aids, Is.EqualTo(1));
            Assert.That(back.LastShare.StreakDays, Is.EqualTo(5));
            Assert.That(back.LastShare.Tints, Is.EqualTo(new[] { 4, 2 }));

            DailyChallengeRecord copy = back.Clone();
            Assert.That(copy.LastShare, Is.Not.SameAs(back.LastShare));
            Assert.That(copy.LastShare!.Tints, Is.EqualTo(new[] { 4, 2 }).And.Not.SameAs(back.LastShare.Tints));
            Assert.That(copy.InProgress!.Aids, Is.EqualTo(3));
        }

        [Test]
        public void Profile_WithoutShareOrAids_WritesNeitherKey()
        {
            var record = new DailyChallengeRecord
            {
                InProgress = new DailyPlayInProgress { DateKey = "2026-10-20", Band = 1, BoardId = "d1_n0002" },
            };
            Profile profile = NewProfile();
            profile.DailyChallenge = ProfileDailyChallengeStore.ToData(record);
            string json = ProfileJson.Serialize(profile);
            Assert.That(json.Contains("\"share\""), Is.False);
            Assert.That(json.Contains("\"aids\""), Is.False);
        }

        [TestCase("{\"profile_schema\": 3, \"daily_challenge\": {\"share\": []}}")]
        [TestCase("{\"profile_schema\": 3, \"daily_challenge\": {\"share\": {\"pours\": 3}}}")]
        [TestCase("{\"profile_schema\": 3, \"daily_challenge\": {\"share\": {\"date\": 20261019}}}")]
        [TestCase("{\"profile_schema\": 3, \"daily_challenge\": {\"share\": {\"date\": \"\"}}}")]
        public void Profile_AShareThatIsNotValid_IsDropped_WithoutCorruption(string json)
        {
            Profile p = ProfileJson.Deserialize(json);
            Assert.That(p.DailyChallenge, Is.Not.Null);
            Assert.That(p.DailyChallenge!.Share, Is.Null);
        }

        [Test]
        public void Profile_WrongTypesInsideTheShare_TakeDefaults()
        {
            Profile p = ProfileJson.Deserialize(
                "{\"profile_schema\": 3, \"daily_challenge\": {\"share\": {\"date\": \"2026-10-19\", \"band\": \"2\", \"pours\": -4, "
                + "\"aids\": null, \"streak\": 2, \"tints\": [1, \"x\", 3]}, "
                + "\"in_progress\": {\"date\": \"2026-10-19\", \"id\": \"d1_n0001\", \"aids\": \"dos\"}}}");
            DailyShareData share = p.DailyChallenge!.Share!;
            Assert.That(share.Date, Is.EqualTo("2026-10-19"));
            Assert.That(share.Band, Is.EqualTo(0));
            Assert.That(share.Pours, Is.EqualTo(0));
            Assert.That(share.Aids, Is.EqualTo(0));
            Assert.That(share.Streak, Is.EqualTo(2));
            Assert.That(share.Tints, Is.EqualTo(new[] { 1, 3 }));
            Assert.That(p.DailyChallenge.InProgress!.Aids, Is.EqualTo(0));
        }

        private static Profile NewProfile()
        {
            return Profile.CreateNew(new ManualClock(DailyFixture.Utc(new DateTime(2026, 10, 19, 10, 0, 0)), DailyFixture.Bogota), 5);
        }
    }
}
