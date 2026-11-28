// Reglas de la Liga por Flotillas de 30 jugadores y Podio Semanal (T10).
// Espejo exacto de Assets/_Project/Scripts/LiveOps/FlotillaLeague.cs.

export const FLOTILLA_BUCKET_SIZE = 30;

export type FlotillaBadge = 'none' | 'gold' | 'silver' | 'bronze';

export interface FlotillaPodiumReward {
  readonly seeds: number;
  readonly badge: FlotillaBadge;
}

export function flotillaPodiumRewardFor(rank: number): FlotillaPodiumReward {
  if (rank === 1) return { seeds: 500, badge: 'gold' };
  if (rank === 2) return { seeds: 300, badge: 'silver' };
  if (rank === 3) return { seeds: 150, badge: 'bronze' };
  return { seeds: 0, badge: 'none' };
}

export function flotillaBucketId(weekId: string, paceBand: number, joinSequence: number): string {
  const band = Math.max(0, Math.min(2, Math.trunc(paceBand)));
  const bucket = Math.max(0, Math.floor(joinSequence / FLOTILLA_BUCKET_SIZE));
  return `${weekId}#b${band}#${bucket}`;
}
