#nullable enable
using System;

namespace AF.LiveOps
{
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
    /// Reglas puras de la Liga por Flotillas de 30 jugadores (T10), sin premio de podio: nadie lo pagaba en el backend y se
    /// quitó por decisión del dueño (2026-11-29). Idénticas al módulo de backend <c>infra/functions/league/flotilla.ts</c>.
    /// Hoy no las usa ni el cliente ni el backend; la cubeta semanal de 06 §6 es de 50 y llega en la 1.2 (<c>docs/dev/liga.md</c>).
    /// </summary>
    public static class FlotillaLeagueRules
    {
        /// <summary>Tamaño objetivo de cada cubeta de Flotilla.</summary>
        public const int BucketSize = 30;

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
