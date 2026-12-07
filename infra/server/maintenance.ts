// Tareas periódicas del servidor propio: el job diario de compras anuladas (en AWS, EventBridge Scheduler a las 03:00
// UTC con 2 reintentos) y el barrido de las filas caducadas (en AWS lo hace el TTL de DynamoDB; DynamoDB Local no
// borra nada solo). Las funciones ya comprueban la caducidad al leer; el barrido solo evita que las tablas crezcan.
import { DeleteCommand, ScanCommand } from '@aws-sdk/lib-dynamodb';
import type { DynamoDBDocumentClient } from '@aws-sdk/lib-dynamodb';
import { isConditionalCheckFailed } from '../functions/shared/ddb.ts';
import { TABLES, TTL_ATTRIBUTE, tableName } from './tables.ts';

/** Milisegundos hasta la próxima hora UTC `hour`:00. */
export function msUntilUtcHour(nowMs: number, hour: number): number {
  const d = new Date(nowMs);
  const next = Date.UTC(d.getUTCFullYear(), d.getUTCMonth(), d.getUTCDate(), hour, 0, 0, 0);
  return next > nowMs ? next - nowMs : next + 24 * 3600_000 - nowMs;
}

/** Ejecuta `fn` con hasta `retries` reintentos y espera exponencial (como los de un destino del Scheduler). */
export async function withRetries<T>(fn: () => Promise<T>, retries: number, baseDelayMs: number, sleep = defaultSleep): Promise<T> {
  let attempt = 0;
  for (;;) {
    try {
      return await fn();
    } catch (e) {
      if (attempt >= retries) throw e;
      await sleep(baseDelayMs * 2 ** attempt);
      attempt++;
    }
  }
}

const defaultSleep = (ms: number): Promise<void> => new Promise((r) => setTimeout(r, ms));

/** Borra las filas con `ttl` vencido de las tablas con TTL. Devuelve cuántas borró por tabla. */
export async function sweepExpired(ddb: DynamoDBDocumentClient, prefix: string, nowMs: number): Promise<Record<string, number>> {
  const nowS = Math.floor(nowMs / 1000);
  const out: Record<string, number> = {};
  for (const t of TABLES.filter((x) => x.ttl)) {
    const name = tableName(prefix, t);
    const keyAttrs = [t.pk, ...(t.sk ? [t.sk.name] : [])];
    let deleted = 0;
    let start: Record<string, unknown> | undefined;
    do {
      const page = await ddb.send(
        new ScanCommand({
          TableName: name,
          FilterExpression: '#t < :now',
          ProjectionExpression: keyAttrs.map((_, i) => `#k${i}`).join(', '),
          ExpressionAttributeNames: { '#t': TTL_ATTRIBUTE, ...Object.fromEntries(keyAttrs.map((k, i) => [`#k${i}`, k])) },
          ExpressionAttributeValues: { ':now': nowS },
          ExclusiveStartKey: start,
        }),
      );
      for (const item of page.Items ?? []) {
        try {
          await ddb.send(
            new DeleteCommand({
              TableName: name,
              Key: Object.fromEntries(keyAttrs.map((k) => [k, item[k]])),
              // Solo si sigue vencida: una escritura posterior pudo renovarla.
              ConditionExpression: '#t < :now',
              ExpressionAttributeNames: { '#t': TTL_ATTRIBUTE },
              ExpressionAttributeValues: { ':now': nowS },
            }),
          );
          deleted++;
        } catch (e) {
          if (!isConditionalCheckFailed(e)) throw e;
        }
      }
      start = page.LastEvaluatedKey;
    } while (start);
    out[t.name] = deleted;
  }
  return out;
}
