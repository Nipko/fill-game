#nullable enable
using System;

namespace AF.LiveOps
{
    /// <summary>
    /// Reglas puras del «Reto Especial de Fin de Semana / Aguas turbias · Bonus ×2» (T7; 06 §4.1; clave RC
    /// <c>ui_murky_bonus_enabled</c>): sin motor y determinista.
    /// </summary>
    public static class DailyChallengeBonus
    {
        /// <summary>Nivel máximo desde el cual el Bonus ×2 queda disponible todos los días cuando RC lo enciende.</summary>
        public const int AlwaysOnFromMaxLevel = 100;

        /// <summary>True si <paramref name="localDate"/> es sábado o domingo.</summary>
        public static bool IsWeekend(DateTime localDate)
        {
            return localDate.DayOfWeek == DayOfWeek.Saturday || localDate.DayOfWeek == DayOfWeek.Sunday;
        }

        /// <summary>
        /// True si el jugador puede jugar el Bonus ×2 hoy: requiere <c>ui_murky_bonus_enabled</c> en true y que sea fin de
        /// semana o que el jugador haya superado <see cref="AlwaysOnFromMaxLevel"/>.
        /// </summary>
        public static bool IsBonusActive(DailyChallengeConfig config, DateTime localDate, int maxLevel)
        {
            if (config == null)
            {
                throw new ArgumentNullException(nameof(config));
            }

            return config.UiMurkyBonusEnabled && (IsWeekend(localDate) || maxLevel >= AlwaysOnFromMaxLevel);
        }

        /// <summary>Semillas efectivas del Reto de hoy (60 base, o 60 × <c>murky_bonus_mult</c> = 120 con bonus activo).</summary>
        public static int EffectiveRewardSeeds(DailyChallengeConfig config, DateTime localDate, int maxLevel)
        {
            if (config == null)
            {
                throw new ArgumentNullException(nameof(config));
            }

            int baseSeeds = config.LiveDailyChallengeReward.Seeds;
            return IsBonusActive(config, localDate, maxLevel)
                ? checked(baseSeeds * config.LiveDailyChallengeReward.MurkyBonusMult)
                : baseSeeds;
        }
    }
}
