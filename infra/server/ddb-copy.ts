// Herramienta de línea de órdenes para mover los datos (docs/dev/backend-mac-mini.md). La ejecuta el dueño: los
// agentes no tienen credenciales de AWS. Sin --endpoint se habla con AWS con las credenciales del entorno
// (AWS_PROFILE=af-prod, AWS_REGION=sa-east-1); con --endpoint, con DynamoDB Local.
//
//   dump  --prefix af-prod --out <archivo.jsonl.gz> [--endpoint <url>] [--tables a,b]
//   load  --prefix af-prod --in <archivo.jsonl.gz> [--endpoint <url>] [--only-missing]
//   delta --prefix af-prod --base <volcado anterior> --new <volcado posterior> [--endpoint <url>]
//         Aplica al destino lo que cambió en el origen entre los dos volcados: filas nuevas, modificadas y borradas.
//   copy  --prefix af-prod (--to-endpoint <url> | --from-endpoint <url>) [--only-missing] [--tables a,b]
//         De AWS a DynamoDB Local o al revés (el otro lado es AWS).
//
// Códigos de salida: 0 bien · 1 fallo · 2 argumentos.
import { DynamoDBClient } from '@aws-sdk/client-dynamodb';
import { applyChanges, diffDumps, dumpToFile, load, readDump, scanAll } from './ddb-dump.ts';
import { ensureTables, TABLES } from './tables.ts';

export type ClientFactory = (endpoint: string | undefined) => DynamoDBClient;

export function parseArgs(argv: readonly string[]): { cmd: string; opts: Map<string, string | true> } {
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

export const defaultClient: ClientFactory = (endpoint) => {
  if (!endpoint) return new DynamoDBClient({ maxAttempts: 5 });
  // DynamoDB Local no comprueba credenciales.
  return new DynamoDBClient({
    endpoint,
    region: process.env.AWS_REGION ?? 'sa-east-1',
    credentials: { accessKeyId: 'local', secretAccessKey: 'local' },
    maxAttempts: 5,
  });
};

export async function run(argv: readonly string[], client: ClientFactory = defaultClient, out: (s: string) => void = console.log, err: (s: string) => void = console.error): Promise<number> {
  let parsed;
  try {
    parsed = parseArgs(argv);
  } catch (e) {
    err(e instanceof Error ? e.message : String(e));
    return 2;
  }
  const { cmd, opts } = parsed;
  const str = (k: string): string | undefined => (typeof opts.get(k) === 'string' ? (opts.get(k) as string) : undefined);
  const prefix = str('prefix');
  if (!prefix || !/^af-(dev|prod)$/.test(prefix)) {
    err('Falta --prefix af-dev|af-prod.');
    return 2;
  }
  const tables = str('tables')?.split(',').map((s) => s.trim()).filter(Boolean);
  const unknown = tables?.filter((t) => !TABLES.some((x) => x.name === t)) ?? [];
  if (unknown.length > 0) {
    err(`Tablas desconocidas: ${unknown.join(', ')}`);
    return 2;
  }
  const onlyMissing = opts.get('only-missing') === true;
  const endpoint = str('endpoint');
  const usage = (): number => {
    err('Uso: ddb-copy dump|load|delta|copy --prefix af-<env> ... (ver la cabecera de server/ddb-copy.ts).');
    return 2;
  };

  switch (cmd) {
    case 'dump': {
      const file = str('out');
      if (!file) return usage();
      const counts = await dumpToFile(client(endpoint), prefix, file, tables);
      out(JSON.stringify({ msg: 'dump_ok', counts }));
      return 0;
    }
    case 'load': {
      const file = str('in');
      if (!file) return usage();
      const c = client(endpoint);
      if (endpoint) await ensureTables(c, prefix);
      const written = await load(c, prefix, readDump(file), { onlyMissing });
      out(JSON.stringify({ msg: 'load_ok', written, only_missing: onlyMissing }));
      return 0;
    }
    case 'delta': {
      const base = str('base');
      const next = str('new');
      if (!base || !next) return usage();
      const applied = await applyChanges(client(endpoint), prefix, diffDumps(readDump(base), readDump(next)));
      out(JSON.stringify({ msg: 'delta_ok', applied }));
      return 0;
    }
    case 'copy': {
      const to = str('to-endpoint');
      const from = str('from-endpoint');
      // Un lado es DynamoDB Local y el otro AWS: con los dos en AWS o los dos locales no hace falta esta herramienta.
      if ((to === undefined) === (from === undefined)) return usage();
      const target = client(to);
      if (to) await ensureTables(target, prefix);
      const written = await load(target, prefix, scanAll(client(from), prefix, tables), { onlyMissing });
      out(JSON.stringify({ msg: 'copy_ok', written, only_missing: onlyMissing }));
      return 0;
    }
    default:
      return usage();
  }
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
