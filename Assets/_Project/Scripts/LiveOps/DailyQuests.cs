#nullable enable
using System;
using AF.Core.Session;
using AF.Economy;
using AF.Save;

namespace AF.LiveOps
{
    /// <summary>Tipo de objetivo de un Encargo diario de TiTino (T9).</summary>
    public enum DailyQuestKind
    {
        /// <summary>Sellar N cuias en la campaña.</summary>
        SealCuias = 0,

        /// <summary>Ganar N niveles de campaña.</summary>
        WinLevels = 1,

        /// <summary>Jugar o completar el Reto del río.</summary>
        PlayDailyChallenge = 2,

        /// <summary>Realizar N vertidos.</summary>
        MakePours = 3,

        /// <summary>Ganar un nivel de campaña sin usar comodines (ni Marea, ni cuias añadidas, ni Morpho, Pororoca o Luciérnaga).</summary>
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

        /// <summary>Sin tramo fijado (perfil anterior a <c>start_level</c>): se fija con el <c>max_level</c> del momento.</summary>
        public const int NoStartLevel = -1;

        public string? DateLocal { get; set; }
        public int[] Progress { get; } = new int[QuestCount];
        public int ClaimedMask { get; set; }
        public bool BonusClaimed { get; set; }

        /// <summary>El <c>max_level</c> con que empezó el día: fija los encargos del día entero (no cambian al subir de tramo).</summary>
        public int StartLevel { get; set; } = NoStartLevel;

        public bool IsClaimed(int index) => (ClaimedMask & (1 << index)) != 0;

        public void ResetFor(string dateLocal, int startLevel)
        {
            DateLocal = dateLocal;
            for (int i = 0; i < QuestCount; i++)
            {
                Progress[i] = 0;
            }

            ClaimedMask = 0;
            BonusClaimed = false;
            StartLevel = Math.Max(0, startLevel);
        }
    }

    /// <summary>
    /// Reglas puras y deterministas de «Encargos de TiTino» (T9): 3 objetivos cortos por fecha local y tramo, sin servidor.
    /// Cada encargo paga <see cref="QuestRewardSeeds"/> semillas (20, D-071) y completar los 3 entrega la Bolsita de TiTino: +1
    /// Morpho o +3 Marea, según el hash FNV-1a de la fecha (bit 0), no según el día par o impar.
    /// <para>
    /// El día de los encargos es el más reciente que se ha visto (<see cref="Roll"/>): una fecha posterior empieza un día nuevo y
    /// una anterior (el reloj del teléfono hacia atrás) no cambia nada, como la Bitácora (<see cref="LoginCalendarRules"/>): así
    /// alternar la fecha A → B → A no da encargos ni Bolsita nuevos. El tramo se fija al empezar el día (<c>StartLevel</c>).
    /// </para>
    /// </summary>
    public static class DailyQuestRules
    {
        public const int QuestRewardSeeds = 20;
        public const int AllClaimedMask = 0b111;

        /// <summary>Genera los 3 encargos deterministas para <paramref name="dateKey"/> y <paramref name="maxLevel"/> (para la UI).</summary>
        public static DailyQuestDef[] Generate(string dateKey, int maxLevel)
        {
            if (string.IsNullOrEmpty(dateKey))
            {
                throw new ArgumentNullException(nameof(dateKey));
            }

            var defs = new DailyQuestDef[DailyQuestRecord.QuestCount];
            for (int i = 0; i < defs.Length; i++)
            {
                defs[i] = Def(dateKey, maxLevel, i);
            }

            return defs;
        }

        /// <summary>El encargo <paramref name="index"/> (0..2) de <see cref="Generate"/>, sin reservar memoria.</summary>
        public static DailyQuestDef Def(string dateKey, int maxLevel, int index)
        {
            if (string.IsNullOrEmpty(dateKey))
            {
                throw new ArgumentNullException(nameof(dateKey));
            }

            uint hash = Fnv1a(dateKey);
            int tier = DailyQuestsData.QuestTier(maxLevel); // el tramo, con la fusión de la nube (CloudMerge)
            bool high = tier == 2;
            switch (index)
            {
                case 0:
                    return (hash & 1u) == 0u
                        ? new DailyQuestDef(DailyQuestKind.SealCuias, high ? 15 : 12, QuestRewardSeeds)
                        : new DailyQuestDef(DailyQuestKind.MakePours, high ? 30 : 20, QuestRewardSeeds);
                case 1:
                    return new DailyQuestDef(DailyQuestKind.WinLevels, high ? 3 : 2, QuestRewardSeeds);
                case 2:
                    return tier >= 1 && ((hash >> 1) & 1u) == 0u
                        ? new DailyQuestDef(DailyQuestKind.PlayDailyChallenge, 1, QuestRewardSeeds)
                        : new DailyQuestDef(DailyQuestKind.CleanWin, 1, QuestRewardSeeds);
                default:
                    throw new ArgumentOutOfRangeException(nameof(index), index, null);
            }
        }

        /// <summary>Premio determinista de la Bolsita de TiTino al completar los 3 encargos: +1 Morpho o +3 Marea (bit 0 del hash de la fecha).</summary>
        public static StockDelta BonusBagReward(string dateKey)
        {
            uint hash = Fnv1a(dateKey);
            return (hash & 1u) == 0u
                ? StockDelta.Of(BoosterKind.Hint, 1)
                : StockDelta.Of(BoosterKind.Undo, 3);
        }

        /// <summary>
        /// Pone <paramref name="record"/> en el día de los encargos: si <paramref name="todayKey"/> es posterior al guardado (o no
        /// hay ninguno), empieza ese día con el tramo de <paramref name="maxLevel"/> y devuelve true; si es el mismo o anterior (reloj
        /// hacia atrás), conserva el día más reciente y su estado. Un registro sin tramo (perfil antiguo) toma
        /// <paramref name="maxLevel"/> (también devuelve true: hay que guardarlo).
        /// </summary>
        public static bool Roll(DailyQuestRecord record, string todayKey, int maxLevel)
        {
            if (record == null)
            {
                throw new ArgumentNullException(nameof(record));
            }

            if (string.IsNullOrEmpty(todayKey))
            {
                throw new ArgumentNullException(nameof(todayKey));
            }

            if (record.DateLocal == null || string.CompareOrdinal(todayKey, record.DateLocal) > 0)
            {
                record.ResetFor(todayKey, maxLevel);
                return true;
            }

            if (record.StartLevel < 0)
            {
                record.StartLevel = Math.Max(0, maxLevel);
                return true;
            }

            return false;
        }

        /// <summary>Avanza el progreso de los encargos de tipo <paramref name="kind"/> en <paramref name="amount"/>.</summary>
        public static bool Record(DailyQuestRecord record, string todayKey, int maxLevel, DailyQuestKind kind, int amount = 1)
        {
            return Record(record, todayKey, maxLevel, kind, amount, out _);
        }

        /// <summary>
        /// Avanza el progreso de los encargos de tipo <paramref name="kind"/> en <paramref name="amount"/>, sin reservar memoria.
        /// <paramref name="completed"/> = algún encargo llegó a su objetivo con este avance (entonces vale la pena guardar).
        /// </summary>
        public static bool Record(DailyQuestRecord record, string todayKey, int maxLevel, DailyQuestKind kind, int amount, out bool completed)
        {
            completed = false;
            if (record == null)
            {
                throw new ArgumentNullException(nameof(record));
            }

            if (amount <= 0)
            {
                return false;
            }

            Roll(record, todayKey, maxLevel);
            string day = record.DateLocal!;
            bool changed = false;
            for (int i = 0; i < DailyQuestRecord.QuestCount; i++)
            {
                DailyQuestDef def = Def(day, record.StartLevel, i);
                if (def.Kind == kind && record.Progress[i] < def.Target)
                {
                    record.Progress[i] = Math.Min(def.Target, record.Progress[i] + amount);
                    changed = true;
                    completed |= record.Progress[i] >= def.Target;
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

            Roll(record, todayKey, maxLevel);
            if (record.IsClaimed(index))
            {
                return 0;
            }

            DailyQuestDef def = Def(record.DateLocal!, record.StartLevel, index);
            if (record.Progress[index] < def.Target)
            {
                return 0;
            }

            record.ClaimedMask |= 1 << index;
            return def.RewardSeeds;
        }

        /// <summary>Reclama la Bolsita de TiTino si los 3 encargos del día ya fueron reclamados.</summary>
        public static StockDelta TryClaimBonus(DailyQuestRecord record, string todayKey)
        {
            if (record == null || string.IsNullOrEmpty(todayKey))
            {
                return StockDelta.None;
            }

            Roll(record, todayKey, record.StartLevel);
            if (record.BonusClaimed || record.ClaimedMask != AllClaimedMask)
            {
                return StockDelta.None;
            }

            record.BonusClaimed = true;
            return BonusBagReward(record.DateLocal!);
        }

        /// <summary>
        /// Cuias que dejó selladas un vertido (R5, R10 c): las de <see cref="AF.Core.Rules.PourEvents.SealedMask"/> (también las que
        /// sella el punto fijo), o la que recibió si el resultado no trae el detalle de las etapas. Sin reservar memoria.
        /// </summary>
        public static int SealsIn(in PourResult pour)
        {
            int mask = pour.Events.SealedMask;
            int n = 0;
            while (mask != 0)
            {
                mask &= mask - 1;
                n++;
            }

            return n == 0 && pour.TargetSealed ? 1 : n;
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
