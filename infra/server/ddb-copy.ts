// Herramienta de línea de órdenes para mover los datos (docs/dev/backend-mac-mini.md). La ejecuta el dueño: los
// agentes no tienen credenciales de AWS.
//
//   dump  --prefix af-prod --out <archivo.jsonl.gz> [--endpoint <url>] [--tables a,b]
//         Sin --endpoint lee de AWS con las credenciales del entorno (AWS_PROFILE=af-prod, AWS_REGION=sa-east-1).
//   load  --prefix af-prod --in <archivo.jsonl.gz> [--endpoint <url>] [--only-missing]
//         Con --endpoint escribe en DynamoDB Local; sin él, en AWS (volver a la nube).
//   copy  --prefix af-prod --to-endpoint <url> [--from-endpoint <url>] [--only-missing] [--tables a,b]
//
// Códigos de salida: 0 bien · 1 fallo · 2 argumentos.
import { DynamoDBClient } from '@aws-sdk/client-dynamodb';
import { dumpToFile, load, readDump, scanAll } from './ddb-dump.ts';
import { ensureTables, TABLES } from './tables.ts';

function args(argv: readonly string[]): { cmd: string; opts: Map<string, string | true> } {
  const [cmd = '', ...rest] = argv;
  const opts = new Map<string, string | true>();
  for (let i = 0; i < rest.length; i++) {
    const a = rest[i];
    if (!a.startsWith('--')) throw new Error(`Argumento inesperado: ${a}`);
    const next = rest[i + 1];
    if (next !== undefined && !next.startsWith('--')) {
      opts.set(a.slice(2), next);
      i++;
    } else {
      opts.set(a.slice(2), true);
    }
  }
  return { cmd, opts };
}

function client(endpoint: string | undefined): DynamoDBClient {
  if (!endpoint) return new DynamoDBClient({ maxAttempts: 5 });
  // DynamoDB Local no comprueba credenciales.
  return new DynamoDBClient({
    endpoint,
    region: process.env.AWS_REGION ?? 'sa-east-1',
    credentials: { accessKeyId: 'local', secretAccessKey: 'local' },
    maxAttempts: 5,
  });
}

export async function run(argv: readonly string[]): Promise<number> {
  let parsed;
  try {
    parsed = args(argv);
  } catch (e) {
    console.error(e instanceof Error ? e.message : String(e));
    return 2;
  }
  const { cmd, opts } = parsed;
  const str = (k: string): string | undefined => (typeof opts.get(k) === 'string' ? (opts.get(k) as string) : undefined);
  const prefix = str('prefix');
  if (!prefix || !/^af-(dev|prod)$/.test(prefix)) {
    console.error('Falta --prefix af-dev|af-prod.');
    return 2;
  }
  const tables = str('tables')?.split(',').map((s) => s.trim()).filter(Boolean);
  const unknown = tables?.filter((t) => !TABLES.some((x) => x.name === t)) ?? [];
  if (unknown.length > 0) {
    console.error(`Tablas desconocidas: ${unknown.join(', ')}`);
    return 2;
  }
  const onlyMissing = opts.get('only-missing') === true;

  switch (cmd) {
    case 'dump': {
      const out = str('out');
      if (!out) return usage();
      const counts = await dumpToFile(client(str('endpoint')), prefix, out, tables);
      console.log(JSON.stringify({ msg: 'dump_ok', counts }));
      return 0;
    }
    case 'load': {
      const input = str('in');
      if (!input) return usage();
      const c = client(str('endpoint'));
      if (str('endpoint')) await ensureTables(c, prefix);
      const written = await load(c, prefix, readDump(input), { onlyMissing });
      console.log(JSON.stringify({ msg: 'load_ok', written, only_missing: onlyMissing }));
      return 0;
    }
    case 'copy': {
      const to = str('to-endpoint');
      if (!to) return usage();
      const target = client(to);
      await ensureTables(target, prefix);
      const written = await load(target, prefix, scanAll(client(str('from-endpoint')), prefix, tables), { onlyMissing });
      console.log(JSON.stringify({ msg: 'copy_ok', written, only_missing: onlyMissing }));
      return 0;
    }
    default:
      return usage();
  }
}

function usage(): number {
  console.error('Uso: ddb-copy dump|load|copy --prefix af-<env> ... (ver la cabecera de server/ddb-copy.ts).');
  return 2;
}

if (process.argv[1] && /ddb-copy\.(ts|mjs)$/.test(process.argv[1])) {
  run(process.argv.slice(2)).then(
    (code) => process.exit(code),
    (e: unknown) => {
      console.error(JSON.stringify({ msg: 'ddb_copy_failed', err: e instanceof Error ? `${e.name}: ${e.message}` : String(e) }));
      process.exit(1);
    },
  );
}
