#nullable enable
using System;
using AF.Economy;
using AF.Platform;
using AF.Save;

namespace AF.LiveOps
{
    /// <summary>Foto de los 3 Encargos diarios de TiTino para la UI (T9).</summary>
    public sealed class DailyQuestSnapshot
    {
        public DailyQuestSnapshot(string dateLocal, DailyQuestDef[] quests, int[] progress, int claimedMask, bool bonusClaimed, StockDelta bonusReward)
        {
            DateLocal = dateLocal;
            Quests = quests;
            Progress = progress;
            ClaimedMask = claimedMask;
            BonusClaimed = bonusClaimed;
            BonusReward = bonusReward;
        }

        public string DateLocal { get; }
        public DailyQuestDef[] Quests { get; }
        public int[] Progress { get; }
        public int ClaimedMask { get; }
        public bool BonusClaimed { get; }
        public StockDelta BonusReward { get; }

        public bool IsClaimed(int index) => (ClaimedMask & (1 << index)) != 0;
        public bool IsComplete(int index) => Progress[index] >= Quests[index].Target;
        public bool CanClaimQuest(int index) => IsComplete(index) && !IsClaimed(index);
        public bool CanClaimBonus => !BonusClaimed && ClaimedMask == DailyQuestRules.AllClaimedMask;

        public int ReadyCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < Quests.Length; i++)
                {
                    if (CanClaimQuest(i))
                    {
                        n++;
                    }
                }

                return n + (CanClaimBonus ? 1 : 0);
            }
        }
    }

    /// <summary>
    /// Servicio de «Encargos de TiTino» (T9): conecta <see cref="DailyQuestRules"/> con el perfil (<see cref="Profile"/>),
    /// la cartera (<see cref="Wallet"/>) y el reloj local (<see cref="IClock"/>). Sin motor ni servidor.
    /// </summary>
    public sealed class DailyQuestService
    {
        private readonly Profile _profile;
        private readonly IProfileStore _store;
        private readonly Wallet _wallet;
        private readonly IClock _clock;

        public DailyQuestService(Profile profile, IProfileStore store, Wallet wallet, IClock clock)
        {
            _profile = profile ?? throw new ArgumentNullException(nameof(profile));
            _store = store ?? throw new ArgumentNullException(nameof(store));
            _wallet = wallet ?? throw new ArgumentNullException(nameof(wallet));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        }

        public DailyQuestSnapshot Peek(int maxLevel)
        {
            string today = _clock.LocalDateKey();
            DailyQuestRecord rec = ReadRecord(today);
            DailyQuestDef[] defs = DailyQuestRules.Generate(today, maxLevel);
            var prog = new int[DailyQuestRecord.QuestCount];
            Array.Copy(rec.Progress, prog, DailyQuestRecord.QuestCount);
            return new DailyQuestSnapshot(today, defs, prog, rec.ClaimedMask, rec.BonusClaimed, DailyQuestRules.BonusBagReward(today));
        }

        public bool Record(int maxLevel, DailyQuestKind kind, int amount = 1)
        {
            string today = _clock.LocalDateKey();
            DailyQuestRecord rec = ReadRecord(today);
            if (!DailyQuestRules.Record(rec, today, maxLevel, kind, amount))
            {
                return false;
            }

            WriteRecord(rec);
            _store.Save(_profile);
            return true;
        }

        public int TryClaimQuest(int maxLevel, int index)
        {
            string today = _clock.LocalDateKey();
            DailyQuestRecord rec = ReadRecord(today);
            int seeds = DailyQuestRules.TryClaimQuest(rec, today, maxLevel, index);
            if (seeds <= 0)
            {
                return 0;
            }

            WriteRecord(rec);
            _wallet.Apply(Transaction.Earn(SeedSource.Calendar, seeds));
            _store.Save(_profile);
            return seeds;
        }

        public StockDelta TryClaimBonus()
        {
            string today = _clock.LocalDateKey();
            DailyQuestRecord rec = ReadRecord(today);
            StockDelta bag = DailyQuestRules.TryClaimBonus(rec, today);
            if (bag.IsZero)
            {
                return StockDelta.None;
            }

            WriteRecord(rec);
            for (int k = 0; k < BoosterKinds.Count; k++)
            {
                int units = bag.Get((BoosterKind)k);
                if (units > 0)
                {
                    _wallet.Apply(Transaction.GrantStock((BoosterKind)k, units));
                }
            }

            _store.Save(_profile);
            return bag;
        }

        private DailyQuestRecord ReadRecord(string today)
        {
            var rec = new DailyQuestRecord();
            DailyQuestsData? data = _profile.DailyQuests;
            if (data != null && string.Equals(data.DateLocal, today, StringComparison.Ordinal))
            {
                rec.DateLocal = data.DateLocal;
                for (int i = 0; i < DailyQuestRecord.QuestCount && i < data.Progress.Count; i++)
                {
                    rec.Progress[i] = Math.Max(0, data.Progress[i]);
                }

                rec.ClaimedMask = data.ClaimedMask;
                rec.BonusClaimed = data.BonusClaimed;
            }
            else
            {
                rec.ResetFor(today);
            }

            return rec;
        }

        private void WriteRecord(DailyQuestRecord rec)
        {
            DailyQuestsData data = _profile.DailyQuests ?? new DailyQuestsData();
            data.DateLocal = rec.DateLocal;
            data.Progress.Clear();
            for (int i = 0; i < DailyQuestRecord.QuestCount; i++)
            {
                data.Progress.Add(rec.Progress[i]);
            }

            data.ClaimedMask = rec.ClaimedMask;
            data.BonusClaimed = rec.BonusClaimed;
            _profile.DailyQuests = data;
        }
    }
}
