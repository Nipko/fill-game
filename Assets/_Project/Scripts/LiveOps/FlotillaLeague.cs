#nullable enable
using System;

namespace AF.LiveOps
{
    /// <summary>Chapa temporal de podio semanal obtenida en «Tu Flotilla» (T10).</summary>
    public enum FlotillaBadge
    {
        None = 0,
        Gold = 1,
        Silver = 2,
        Bronze = 3,
    }

    /// <summary>Premio semanal de podio en «Tu Flotilla» (lunes 12:00 UTC).</summary>
    public readonly struct FlotillaPodiumReward
    {
        public FlotillaPodiumReward(int seeds, FlotillaBadge badge)
        {
            Seeds = seeds;
            Badge = badge;
        }

        public int Seeds { get; }
        public FlotillaBadge Badge { get; }
        public bool HasReward => Seeds > 0 || Badge != FlotillaBadge.None;
    }

    /// <summary>Micro-aviso tras una victoria cuando el jugador supera a un rival en su Flotilla (T10).</summary>
    public readonly struct FlotillaOvertake
    {
        public FlotillaOvertake(int newRank, int ranksGained, int pointsToPodium)
        {
            NewRank = newRank;
            RanksGained = ranksGained;
            PointsToPodium = pointsToPodium;
        }

        public int NewRank { get; }
        public int RanksGained { get; }
        public int PointsToPodium { get; }
        public bool Overtook => RanksGained > 0;
        public bool OnPodium => NewRank >= 1 && NewRank <= 3;
    }

    /// <summary>
    /// Reglas puras de la Liga por Flotillas de 30 jugadores y Podio Semanal (T10).
    /// Idénticas al módulo de backend <c>infra/functions/league/flotilla.ts</c>.
    /// </summary>
    public static class FlotillaLeagueRules
    {
        /// <summary>Tamaño objetivo de cada cubeta de Flotilla.</summary>
        public const int BucketSize = 30;

        /// <summary>Premio de podio del puesto 1 (semillas).</summary>
        public const int Rank1Seeds = 500;

        /// <summary>Premio de podio del puesto 2 (semillas).</summary>
        public const int Rank2Seeds = 300;

        /// <summary>Premio de podio del puesto 3 (semillas).</summary>
        public const int Rank3Seeds = 150;

        /// <summary>Premio semanal de podio para el puesto <paramref name="rank"/> (1-3; 0 fuera del podio).</summary>
        public static FlotillaPodiumReward PodiumRewardFor(int rank)
        {
            switch (rank)
            {
                case 1: return new FlotillaPodiumReward(Rank1Seeds, FlotillaBadge.Gold);
                case 2: return new FlotillaPodiumReward(Rank2Seeds, FlotillaBadge.Silver);
                case 3: return new FlotillaPodiumReward(Rank3Seeds, FlotillaBadge.Bronze);
                default: return new FlotillaPodiumReward(0, FlotillaBadge.None);
            }
        }

        /// <summary>
        /// Asigna deterministamente un jugador a una cubeta de Flotilla de <see cref="BucketSize"/> jugadores según su orden de
        /// entrada en la semana (<paramref name="joinSequence"/> ≥ 0) y su banda de ritmo (<paramref name="paceBand"/> 0..2).
        /// </summary>
        public static string BucketId(string weekId, int paceBand, int joinSequence)
        {
            if (string.IsNullOrEmpty(weekId))
            {
                throw new ArgumentNullException(nameof(weekId));
            }

            int band = paceBand < 0 ? 0 : paceBand > 2 ? 2 : paceBand;
            int bucket = joinSequence < 0 ? 0 : joinSequence / BucketSize;
            return weekId + "#b" + band + "#" + bucket;
        }

        /// <summary>Calcula el micro-aviso de adelantamiento tras sumar puntos en la Flotilla.</summary>
        public static FlotillaOvertake ComputeOvertake(int rankBefore, int rankAfter, int playerPoints, int rank3Points)
        {
            int gained = rankBefore > 0 && rankAfter > 0 && rankAfter < rankBefore ? rankBefore - rankAfter : 0;
            int toPodium = rankAfter <= 3 ? 0 : Math.Max(1, (rank3Points - playerPoints) + 1);
            return new FlotillaOvertake(rankAfter, gained, toPodium);
        }
    }
}
