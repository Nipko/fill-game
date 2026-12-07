// Arranque del servidor propio (Mac mini, D-035 añadido): API v1, job diario y barrido de caducados en un proceso.
// Todo se configura por variables de entorno (deploy/mac-mini/README.md); los secretos son rutas de archivo.
import { readdirSync, rmSync } from 'node:fs';
import { createServer } from 'node:http';
import * as path from 'node:path';
import { DescribeTableCommand, DynamoDBClient } from '@aws-sdk/client-dynamodb';
import contract from '../contracts/v1/index.json' with { type: 'json' };
import type { HttpHandler } from '../functions/shared/http.ts';
import { realDdb } from '../functions/shared/runtime.ts';
import { handler as deleteAccount } from '../functions/delete-account/handler.ts';
import { handler as leagueAvatar } from '../functions/league-avatar/handler.ts';
import { handler as leagueBoard } from '../functions/league-board/handler.ts';
import { handler as leagueWins } from '../functions/league-wins/handler.ts';
import { handler as restoreLedger } from '../functions/restore-ledger/handler.ts';
import { handler as rewardedSsv } from '../functions/rewarded-ssv/handler.ts';
import { handler as verifyPurchase } from '../functions/verify-purchase/handler.ts';
import { handler as voidedJob } from '../functions/voided-purchases-job/handler.ts';
import { createApp } from './app.ts';
import type { RouteSpec } from './app.ts';
import { firebaseIdTokenVerifier } from './auth.ts';
import { dumpToFile } from './ddb-dump.ts';
import { msUntilUtcHour, sweepExpired, withRetries } from './maintenance.ts';
import { ensureTables, tableEnv, tableName, TABLES } from './tables.ts';

const HANDLERS: Record<string, HttpHandler> = {
  'verify-purchase': verifyPurchase,
  'restore-ledger': restoreLedger,
  'rewarded-ssv': rewardedSsv,
  'delete-account': deleteAccount,
  'league-wins': leagueWins,
  'league-board': leagueBoard,
  'league-avatar': leagueAvatar,
};

const log = (fields: Record<string, unknown>): void => console.log(JSON.stringify({ level: 'INFO', ...fields }));

function required(name: string): string {
  const v = process.env[name];
  if (!v) throw new Error(`Falta la variable de entorno ${name}.`);
  return v;
}

async function main(): Promise<void> {
  const envName = required('AF_ENV');
  if (envName !== 'dev' && envName !== 'prod') throw new Error('AF_ENV debe ser dev o prod.');
  const projectId = required('AF_FIREBASE_PROJECT_ID');
  const prefix = process.env.AF_TABLE_PREFIX ?? `af-${envName}`;
  // Las funciones leen las tablas de AF_TABLE_*: se fijan antes de la primera petición (las dependencias son perezosas).
  Object.assign(process.env, tableEnv(prefix));
  if (process.env.AF_SECRET_SOURCE !== 'file') throw new Error('El servidor propio lee los secretos de archivos: AF_SECRET_SOURCE=file.');
  if (envName === 'prod' && process.env.AF_FAKE_PLAY_VERIFIER) throw new Error('El verificador falso no existe en prod.');

  const role = process.env.AF_ROLE ?? 'all';
  const port = Number(process.env.PORT ?? '8080');
  const raw = new DynamoDBClient({ maxAttempts: 3 });

  if (process.env.AF_DDB_ENSURE_TABLES === '1') {
    // DynamoDB Local puede tardar unos segundos en aceptar conexiones tras un reinicio de la Mac.
    const created = await withRetries(() => ensureTables(raw, prefix), 6, 1000);
    if (created.length > 0) log({ msg: 'tables_created', tables: created });
  }

  const job = { lastOkMs: 0, lastError: '' };

  if (role === 'all' || role === 'api') {
    const routes: RouteSpec[] = contract.operations.map((op) => {
      const handler = HANDLERS[op.function];
      if (!handler) throw new Error(`Función sin manejador en el servidor: ${op.function}`);
      return {
        method: op.method as 'GET' | 'POST',
        path: op.path,
        auth: op.auth as 'firebase' | 'none',
        throttle: op.throttle as 'default' | 'delete',
        handler,
      };
    });
    const app = createApp({
      routes,
      idTokens: firebaseIdTokenVerifier(projectId),
      // Los de lib/config.ts (apiThrottle y deleteThrottle).
      throttle: { default: { rateLimit: 50, burstLimit: 100 }, delete: { rateLimit: 2, burstLimit: 5 } },
      corsOrigins: (process.env.AF_CORS_ORIGINS ?? '').split(',').map((s) => s.trim()).filter(Boolean),
      health: async () => {
        try {
          await raw.send(new DescribeTableCommand({ TableName: tableName(prefix, TABLES.find((t) => t.name === 'jobs')!) }));
          return { ok: true, detail: { env: envName, job_last_ok_ms: job.lastOkMs || null } };
        } catch {
          return { ok: false, detail: { env: envName, db: 'unreachable' } };
        }
      },
    });
    const server = createServer(app);
    server.keepAliveTimeout = 65_000;
    server.listen(port, () => log({ msg: 'listening', port, env: envName, role }));
    const stop = (): void => {
      log({ msg: 'stopping' });
      server.close(() => process.exit(0));
      setTimeout(() => process.exit(0), 10_000).unref();
    };
    process.on('SIGTERM', stop);
    process.on('SIGINT', stop);
  }

  if (role === 'all' || role === 'jobs') {
    const runJob = async (): Promise<void> => {
      try {
        // Dos reintentos, como el Scheduler de AWS; un fallo final queda en el log (voided_job_failed) y en /healthz.
        await withRetries(() => voidedJob(), 2, 60_000);
        job.lastOkMs = Date.now();
      } catch (e) {
        job.lastError = e instanceof Error ? e.name : 'error';
        console.error(JSON.stringify({ level: 'ERROR', msg: 'voided_job_failed', err: job.lastError }));
      }
      setTimeout(() => void runJob(), msUntilUtcHour(Date.now(), 3)).unref();
    };
    setTimeout(() => void runJob(), msUntilUtcHour(Date.now(), 3)).unref();

    const sweep = async (): Promise<void> => {
      try {
        const deleted = await sweepExpired(realDdb(), prefix, Date.now());
        log({ msg: 'sweep_ok', deleted });
      } catch (e) {
        console.error(JSON.stringify({ level: 'ERROR', msg: 'sweep_failed', err: e instanceof Error ? e.name : 'error' }));
      }
    };
    setInterval(() => void sweep(), 3600_000).unref();

    // Copia diaria a las 04:00 UTC en AF_BACKUP_DIR (una carpeta del anfitrión); se guardan las últimas 14.
    const backupDir = process.env.AF_BACKUP_DIR;
    if (backupDir) {
      const backup = async (): Promise<void> => {
        try {
          const file = path.join(backupDir, `tintalu-${envName}-${new Date().toISOString().slice(0, 10)}.jsonl.gz`);
          const counts = await dumpToFile(raw, prefix, file);
          const old = readdirSync(backupDir).filter((f) => /^tintalu-.*\.jsonl\.gz$/.test(f)).sort().slice(0, -14);
          for (const f of old) rmSync(path.join(backupDir, f));
          log({ msg: 'backup_ok', counts, removed: old.length });
        } catch (e) {
          console.error(JSON.stringify({ level: 'ERROR', msg: 'backup_failed', err: e instanceof Error ? e.name : 'error' }));
        }
        setTimeout(() => void backup(), msUntilUtcHour(Date.now(), 4)).unref();
      };
      setTimeout(() => void backup(), msUntilUtcHour(Date.now(), 4)).unref();
    }
    if (role === 'jobs') setInterval(() => undefined, 1 << 30); // mantiene vivo el proceso sin servidor HTTP
  }
}

main().catch((e: unknown) => {
  console.error(JSON.stringify({ level: 'ERROR', msg: 'startup_failed', detail: e instanceof Error ? e.message : String(e) }));
  process.exit(1);
});
