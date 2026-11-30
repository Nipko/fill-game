// Reglas de la Liga por Flotillas de 30 jugadores (T10), sin premio de podio (decisión del dueño del 2026-11-29: nadie lo
// pagaba). Espejo exacto de Assets/_Project/Scripts/LiveOps/FlotillaLeague.cs. Hoy no lo usa ninguna ruta; la cubeta
// semanal de GDD 06 §6 es de 50 y llega en la 1.2 (docs/dev/liga.md).

export const FLOTILLA_BUCKET_SIZE = 30;

export function flotillaBucketId(weekId: string, paceBand: number, joinSequence: number): string {
  const band = Math.max(0, Math.min(2, Math.trunc(paceBand)));
  const bucket = Math.max(0, Math.floor(joinSequence / FLOTILLA_BUCKET_SIZE));
  return `${weekId}#b${band}#${bucket}`;
}
