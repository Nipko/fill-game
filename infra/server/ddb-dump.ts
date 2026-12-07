// Volcado y carga de las tablas de DynamoDB en JSON por líneas comprimido (formato AttributeValue). Sirve para tres
// cosas con el mismo código: migrar de AWS a la Mac mini, la copia de seguridad diaria y volver a AWS.
// El archivo lleva datos personales seudónimos (UID de Firebase): se trata como un secreto y se borra al terminar.
import { createReadStream, createWriteStream, renameSync, rmSync } from 'node:fs';
import { createInterface } from 'node:readline';
import { pipeline } from 'node:stream/promises';
import { Readable } from 'node:stream';
import { createGunzip, createGzip } from 'node:zlib';
import { BatchWriteItemCommand, DeleteItemCommand, PutItemCommand, ScanCommand } from '@aws-sdk/client-dynamodb';
import type { AttributeValue, DynamoDBClient } from '@aws-sdk/client-dynamodb';
import { TABLES, tableName } from './tables.ts';
import type { TableSchema } from './tables.ts';

type Item = Record<string, AttributeValue>;

export interface DumpLine {
  readonly table: string;
  readonly item: Item;
}

/** Un cambio entre dos volcados: escribir la fila nueva o borrar la que ya no está. */
export interface Change {
  readonly table: string;
  readonly op: 'put' | 'delete';
  readonly item: Item;
}

const byName = new Map(TABLES.map((t) => [t.name, t]));

function schemaOf(table: string): TableSchema {
  const t = byName.get(table);
  if (!t) throw new Error(`Tabla desconocida en el volcado: ${table}`);
  return t;
}

/**
 * Los atributos binarios (B, BS) no sobreviven a JSON.stringify: ninguna función los escribe, y si apareciera uno se
 * para en lugar de perderlo sin avisar.
 */
function assertNoBinary(value: AttributeValue, table: string): void {
  if ('B' in value && value.B !== undefined) throw new Error(`Atributo binario en ${table}: el volcado no lo admite.`);
  if ('BS' in value && value.BS !== undefined) throw new Error(`Atributo binario en ${table}: el volcado no lo admite.`);
  if ('M' in value && value.M) for (const v of Object.values(value.M)) assertNoBinary(v, table);
  if ('L' in value && value.L) for (const v of value.L) assertNoBinary(v, table);
}

/** Clave de una fila dentro de su tabla (partición y, si la hay, ordenación). */
export function keyOf(table: string, item: Item): string {
  const t = schemaOf(table);
  return JSON.stringify([item[t.pk], t.sk ? item[t.sk.name] : null]);
}

function keyItem(table: string, item: Item): Item {
  const t = schemaOf(table);
  return { [t.pk]: item[t.pk], ...(t.sk ? { [t.sk.name]: item[t.sk.name] } : {}) };
}

/** JSON con las claves ordenadas: dos filas iguales dan el mismo texto aunque DynamoDB las devuelva en otro orden. */
function canonical(v: unknown): string {
  if (Array.isArray(v)) return `[${v.map(canonical).join(',')}]`;
  if (v && typeof v === 'object') {
    return `{${Object.keys(v).sort().map((k) => `${JSON.stringify(k)}:${canonical((v as Record<string, unknown>)[k])}`).join(',')}}`;
  }
  return JSON.stringify(v);
}

/** Recorre todas las filas de las tablas (`only`: nombres sin prefijo). */
export async function* scanAll(client: DynamoDBClient, prefix: string, only?: readonly string[]): AsyncGenerator<DumpLine> {
  for (const t of TABLES) {
    if (only && !only.includes(t.name)) continue;
    let start: Item | undefined;
    do {
      const page = await client.send(new ScanCommand({ TableName: tableName(prefix, t), ExclusiveStartKey: start, ConsistentRead: true }));
      for (const item of page.Items ?? []) {
        for (const v of Object.values(item)) assertNoBinary(v, t.name);
        yield { table: t.name, item };
      }
      start = page.LastEvaluatedKey;
    } while (start);
  }
}

/** Escribe un volcado en `file` (.jsonl.gz): primero en un temporal y, solo si termina, con su nombre. */
export async function writeDump(source: AsyncIterable<DumpLine>, file: string): Promise<Record<string, number>> {
  const counts: Record<string, number> = {};
  async function* lines(): AsyncGenerator<string> {
    for await (const l of source) {
      counts[l.table] = (counts[l.table] ?? 0) + 1;
      yield `${JSON.stringify(l)}\n`;
    }
  }
  const tmp = `${file}.partial`;
  try {
    await pipeline(Readable.from(lines()), createGzip(), createWriteStream(tmp, { mode: 0o600 }));
    renameSync(tmp, file);
  } catch (e) {
    rmSync(tmp, { force: true });
    throw e;
  }
  return counts;
}

/** Vuelca las tablas de `prefix` en `file`. Devuelve las filas por tabla. */
export function dumpToFile(client: DynamoDBClient, prefix: string, file: string, only?: readonly string[]): Promise<Record<string, number>> {
  return writeDump(scanAll(client, prefix, only), file);
}

/** Lee un volcado. */
export async function* readDump(file: string): AsyncGenerator<DumpLine> {
  const rl = createInterface({ input: createReadStream(file).pipe(createGunzip()), crlfDelay: Infinity });
  for await (const line of rl) {
    if (line.trim()) yield JSON.parse(line) as DumpLine;
  }
}

/**
 * Cambios de `next` respecto a `base` (dos volcados del mismo origen): filas nuevas o modificadas (put) y filas que ya
 * no están (delete, p. ej. una cuenta borrada). Con eso, la copia final de una mudanza trae también las actualizaciones
 * y los borrados de la ventana, no solo las filas nuevas.
 */
export async function* diffDumps(base: AsyncIterable<DumpLine>, next: AsyncIterable<DumpLine>): AsyncGenerator<Change> {
  const before = new Map<string, { table: string; item: Item; text: string }>();
  for await (const { table, item } of base) before.set(`${table}\u0000${keyOf(table, item)}`, { table, item, text: canonical(item) });
  for await (const { table, item } of next) {
    const k = `${table}\u0000${keyOf(table, item)}`;
    const old = before.get(k);
    before.delete(k);
    if (!old || old.text !== canonical(item)) yield { table, op: 'put', item };
  }
  for (const { table, item } of before.values()) yield { table, op: 'delete', item: keyItem(table, item) };
}

export interface LoadOptions {
  /** Solo las filas que no existen en el destino (PutItem condicional). */
  readonly onlyMissing?: boolean;
  readonly sleep?: (ms: number) => Promise<void>;
}

/** Carga filas en las tablas de `prefix` (sobrescribe las que existan). Devuelve las escritas por tabla. */
export async function load(client: DynamoDBClient, prefix: string, source: AsyncIterable<DumpLine>, opts: LoadOptions = {}): Promise<Record<string, number>> {
  const sleep = opts.sleep ?? ((ms: number) => new Promise<void>((r) => setTimeout(r, ms)));
  const written: Record<string, number> = {};
  const batches = new Map<string, Item[]>();

  const flush = async (table: string): Promise<void> => {
    let items = batches.get(table) ?? [];
    batches.set(table, []);
    const name = tableName(prefix, schemaOf(table));
    for (let attempt = 0; items.length > 0; attempt++) {
      if (attempt >= 8) throw new Error(`No se pudieron escribir ${items.length} filas en ${name}.`);
      const out = await client.send(new BatchWriteItemCommand({ RequestItems: { [name]: items.map((Item) => ({ PutRequest: { Item } })) } }));
      const left = out.UnprocessedItems?.[name] ?? [];
      written[table] = (written[table] ?? 0) + items.length - left.length;
      items = left.map((r) => r.PutRequest!.Item!);
      if (items.length > 0) await sleep(100 * 2 ** attempt);
    }
  };

  for await (const { table, item } of source) {
    const t = schemaOf(table);
    if (opts.onlyMissing) {
      try {
        await client.send(
          new PutItemCommand({
            TableName: tableName(prefix, t),
            Item: item,
            ConditionExpression: 'attribute_not_exists(#pk)',
            ExpressionAttributeNames: { '#pk': t.pk },
          }),
        );
        written[table] = (written[table] ?? 0) + 1;
      } catch (e) {
        if (!(e instanceof Error && e.name === 'ConditionalCheckFailedException')) throw e;
      }
      continue;
    }
    const b = batches.get(table) ?? [];
    b.push(item);
    batches.set(table, b);
    if (b.length === 25) await flush(table);
  }
  for (const table of [...batches.keys()]) await flush(table);
  return written;
}

/** Aplica cambios (diffDumps) a las tablas de `prefix`. Devuelve los aplicados por tabla y operación. */
export async function applyChanges(client: DynamoDBClient, prefix: string, changes: AsyncIterable<Change>): Promise<Record<string, { put: number; delete: number }>> {
  const out: Record<string, { put: number; delete: number }> = {};
  for await (const c of changes) {
    const name = tableName(prefix, schemaOf(c.table));
    if (c.op === 'put') await client.send(new PutItemCommand({ TableName: name, Item: c.item }));
    else await client.send(new DeleteItemCommand({ TableName: name, Key: keyItem(c.table, c.item) }));
    const r = (out[c.table] ??= { put: 0, delete: 0 });
    r[c.op]++;
  }
  return out;
}
