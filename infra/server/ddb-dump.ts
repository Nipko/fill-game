// Volcado y carga de las tablas de DynamoDB en JSON por líneas comprimido (formato AttributeValue, sin pérdidas).
// Sirve para tres cosas con el mismo código: migrar de AWS a la Mac mini, la copia de seguridad diaria y volver a AWS.
// El archivo lleva datos personales seudónimos (UID de Firebase): se trata como un secreto y se borra al terminar.
import { createReadStream, createWriteStream } from 'node:fs';
import { createInterface } from 'node:readline';
import { pipeline } from 'node:stream/promises';
import { Readable } from 'node:stream';
import { createGunzip, createGzip } from 'node:zlib';
import { BatchWriteItemCommand, PutItemCommand, ScanCommand } from '@aws-sdk/client-dynamodb';
import type { AttributeValue, DynamoDBClient } from '@aws-sdk/client-dynamodb';
import { TABLES, tableName } from './tables.ts';

type Item = Record<string, AttributeValue>;

export interface DumpLine {
  readonly table: string;
  readonly item: Item;
}

/** Recorre todas las filas de las tablas (`only`: nombres sin prefijo). */
export async function* scanAll(client: DynamoDBClient, prefix: string, only?: readonly string[]): AsyncGenerator<DumpLine> {
  for (const t of TABLES) {
    if (only && !only.includes(t.name)) continue;
    let start: Item | undefined;
    do {
      const page = await client.send(new ScanCommand({ TableName: tableName(prefix, t), ExclusiveStartKey: start, ConsistentRead: true }));
      for (const item of page.Items ?? []) yield { table: t.name, item };
      start = page.LastEvaluatedKey;
    } while (start);
  }
}

/** Escribe el volcado en `file` (.jsonl.gz). Devuelve las filas por tabla. */
export async function dumpToFile(client: DynamoDBClient, prefix: string, file: string, only?: readonly string[]): Promise<Record<string, number>> {
  const counts: Record<string, number> = {};
  async function* lines(): AsyncGenerator<string> {
    for await (const l of scanAll(client, prefix, only)) {
      counts[l.table] = (counts[l.table] ?? 0) + 1;
      yield `${JSON.stringify(l)}\n`;
    }
  }
  await pipeline(Readable.from(lines()), createGzip(), createWriteStream(file, { mode: 0o600 }));
  return counts;
}

/** Lee un volcado. */
export async function* readDump(file: string): AsyncGenerator<DumpLine> {
  const rl = createInterface({ input: createReadStream(file).pipe(createGunzip()), crlfDelay: Infinity });
  for await (const line of rl) {
    if (line.trim()) yield JSON.parse(line) as DumpLine;
  }
}

export interface LoadOptions {
  /** Solo las filas que no existen en el destino (PutItem condicional): para la copia final de una mudanza. */
  readonly onlyMissing?: boolean;
  readonly sleep?: (ms: number) => Promise<void>;
}

/** Carga filas en las tablas de `prefix`. Devuelve las escritas por tabla. */
export async function load(client: DynamoDBClient, prefix: string, source: AsyncIterable<DumpLine>, opts: LoadOptions = {}): Promise<Record<string, number>> {
  const sleep = opts.sleep ?? ((ms: number) => new Promise<void>((r) => setTimeout(r, ms)));
  const byName = new Map(TABLES.map((t) => [t.name, t]));
  const written: Record<string, number> = {};
  const batches = new Map<string, Item[]>();

  const flush = async (table: string): Promise<void> => {
    let items = batches.get(table) ?? [];
    batches.set(table, []);
    const name = tableName(prefix, byName.get(table)!);
    for (let attempt = 0; items.length > 0; attempt++) {
      if (attempt > 8) throw new Error(`No se pudieron escribir ${items.length} filas en ${name}.`);
      const out = await client.send(new BatchWriteItemCommand({ RequestItems: { [name]: items.map((Item) => ({ PutRequest: { Item } })) } }));
      const left = out.UnprocessedItems?.[name] ?? [];
      written[table] = (written[table] ?? 0) + items.length - left.length;
      items = left.map((r) => r.PutRequest!.Item!);
      if (items.length > 0) await sleep(100 * 2 ** attempt);
    }
  };

  for await (const { table, item } of source) {
    const t = byName.get(table);
    if (!t) throw new Error(`Tabla desconocida en el volcado: ${table}`);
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
