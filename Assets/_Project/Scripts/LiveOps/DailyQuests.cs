#nullable enable
using System;
using AF.Economy;

namespace AF.LiveOps
{
    /// <summary>Tipo de objetivo de un Encargo diario de TiTino (T9).</summary>
    public enum DailyQuestKind
    {
        /// <summary>Sellar N cuias (campaña o Reto).</summary>
        SealCuias = 0,

        /// <summary>Ganar N niveles de campaña.</summary>
        WinLevels = 1,

        /// <summary>Jugar o completar el Reto del río.</summary>
        PlayDailyChallenge = 2,

        /// <summary>Realizar N vertidos.</summary>
        MakePours = 3,

        /// <summary>Ganar un nivel sin usar comodines.</summary>
        CleanWin = 4,
    }

    /// <summary>Definición inmutable de un Encargo diario de TiTino.</summary>
    public readonly struct DailyQuestDef
    {
        public DailyQuestDef(DailyQuestKind kind, int target, int rewardSeeds)
        {
            Kind = kind;
            Target = target;
            RewardSeeds = rewardSeeds;
        }

        public DailyQuestKind Kind { get; }
        public int Target { get; }
        public int RewardSeeds { get; }
    }

    /// <summary>Estado persistible de los 3 Encargos diarios de una fecha local (<c>yyyy-MM-dd</c>).</summary>
    public sealed class DailyQuestRecord
    {
        public const int QuestCount = 3;

        public string? DateLocal { get; set; }
        public int[] Progress { get; } = new int[QuestCount];
        public int ClaimedMask { get; set; }
        public bool BonusClaimed { get; set; }

        public bool IsClaimed(int index) => (ClaimedMask & (1 << index)) != 0;

        public void ResetFor(string dateLocal)
        {
            DateLocal = dateLocal;
            for (int i = 0; i < QuestCount; i++)
            {
                Progress[i] = 0;
            }

            ClaimedMask = 0;
            BonusClaimed = false;
        }
    }

    /// <summary>
    /// Reglas puras y deterministas de «Encargos de TiTino» (T9): 3 objetivos cortos por fecha local y tramo, sin servidor.
    /// Cada encargo paga 30 semillas y completar los 3 entrega la Bolsita de TiTino (+1 Morpho en días pares, +3 Marea en impares).
    /// </summary>
    public static class DailyQuestRules
    {
        public const int QuestRewardSeeds = 30;
        public const int AllClaimedMask = 0b111;

        /// <summary>Genera los 3 encargos deterministas para <paramref name="dateKey"/> y <paramref name="maxLevel"/>.</summary>
        public static DailyQuestDef[] Generate(string dateKey, int maxLevel)
        {
            if (string.IsNullOrEmpty(dateKey))
            {
                throw new ArgumentNullException(nameof(dateKey));
            }

            uint hash = Fnv1a(dateKey);
            int sealTarget = maxLevel >= 40 ? 15 : 12;
            int winTarget = maxLevel >= 40 ? 3 : 2;
            int pourTarget = maxLevel >= 40 ? 30 : 20;

            var q0 = (hash & 1u) == 0u
                ? new DailyQuestDef(DailyQuestKind.SealCuias, sealTarget, QuestRewardSeeds)
                : new DailyQuestDef(DailyQuestKind.MakePours, pourTarget, QuestRewardSeeds);

            var q1 = new DailyQuestDef(DailyQuestKind.WinLevels, winTarget, QuestRewardSeeds);

            var q2 = maxLevel >= 10 && ((hash >> 1) & 1u) == 0u
                ? new DailyQuestDef(DailyQuestKind.PlayDailyChallenge, 1, QuestRewardSeeds)
                : new DailyQuestDef(DailyQuestKind.CleanWin, 1, QuestRewardSeeds);

            return new[] { q0, q1, q2 };
        }

        /// <summary>Premio determinista de la Bolsita de TiTino al completar los 3 encargos: +1 Morpho o +3 Marea.</summary>
        public static StockDelta BonusBagReward(string dateKey)
        {
            uint hash = Fnv1a(dateKey);
            return (hash & 1u) == 0u
                ? StockDelta.Of(BoosterKind.Hint, 1)
                : StockDelta.Of(BoosterKind.Undo, 3);
        }

        /// <summary>Avanza el progreso de los encargos de tipo <paramref name="kind"/> en <paramref name="amount"/>.</summary>
        public static bool Record(DailyQuestRecord record, string todayKey, int maxLevel, DailyQuestKind kind, int amount = 1)
        {
            if (record == null)
            {
                throw new ArgumentNullException(nameof(record));
            }

            if (amount <= 0)
            {
                return false;
            }

            if (!string.Equals(record.DateLocal, todayKey, StringComparison.Ordinal))
            {
                record.ResetFor(todayKey);
            }

            DailyQuestDef[] defs = Generate(todayKey, maxLevel);
            bool changed = false;
            for (int i = 0; i < DailyQuestRecord.QuestCount; i++)
            {
                if (defs[i].Kind == kind && record.Progress[i] < defs[i].Target)
                {
                    record.Progress[i] = Math.Min(defs[i].Target, record.Progress[i] + amount);
                    changed = true;
                }
            }

            return changed;
        }

        /// <summary>Reclama las semillas del encargo <paramref name="index"/> (0..2) si está completo y no reclamado.</summary>
        public static int TryClaimQuest(DailyQuestRecord record, string todayKey, int maxLevel, int index)
        {
            if (record == null || index < 0 || index >= DailyQuestRecord.QuestCount)
            {
                return 0;
            }

            if (!string.Equals(record.DateLocal, todayKey, StringComparison.Ordinal) || record.IsClaimed(index))
            {
                return 0;
            }

            DailyQuestDef[] defs = Generate(todayKey, maxLevel);
            if (record.Progress[index] < defs[index].Target)
            {
                return 0;
            }

            record.ClaimedMask |= 1 << index;
            return defs[index].RewardSeeds;
        }

        /// <summary>Reclama la Bolsita de TiTino si los 3 encargos ya fueron reclamados hoy.</summary>
        public static StockDelta TryClaimBonus(DailyQuestRecord record, string todayKey)
        {
            if (record == null || !string.Equals(record.DateLocal, todayKey, StringComparison.Ordinal))
            {
                return StockDelta.None;
            }

            if (record.BonusClaimed || record.ClaimedMask != AllClaimedMask)
            {
                return StockDelta.None;
            }

            record.BonusClaimed = true;
            return BonusBagReward(todayKey);
        }

        private static uint Fnv1a(string s)
        {
            uint h = 2166136261u;
            for (int i = 0; i < s.Length; i++)
            {
                h ^= s[i];
                h *= 16777619u;
            }

            return h;
        }
    }
}
