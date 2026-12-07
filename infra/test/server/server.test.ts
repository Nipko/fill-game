// Servidor propio (infra/server/): mismo comportamiento que API Gateway delante de las mismas funciones.
import { createServer } from 'node:http';
import type { AddressInfo } from 'node:net';
import { mkdtempSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import * as path from 'node:path';
import { DeleteCommand, DynamoDBDocumentClient, ScanCommand } from '@aws-sdk/lib-dynamodb';
import { DynamoDBClient } from '@aws-sdk/client-dynamodb';
import { mockClient } from 'aws-sdk-client-mock';
import { createLocalJWKSet, exportJWK, generateKeyPair, SignJWT } from 'jose';
import { afterAll, beforeAll, describe, expect, it } from 'vitest';
import type { HttpEvent } from '../../functions/shared/http.ts';
import { FileSecretSource } from '../../functions/shared/secrets.ts';
import contract from '../../contracts/v1/index.json' with { type: 'json' };
import { createApp } from '../../server/app.ts';
import type { RouteSpec } from '../../server/app.ts';
import { firebaseIdTokenVerifier } from '../../server/auth.ts';
import { msUntilUtcHour, sweepExpired, withRetries } from '../../server/maintenance.ts';
import { createTableInput, TABLES, tableEnv } from '../../server/tables.ts';
import { TokenBucket } from '../../server/throttle.ts';
import { build, PROD, resourcesOfType } from '../helpers.ts';

const PROJECT = 'tintalu-test';

describe('tablas del servidor = tablas del CDK', () => {
  const { t } = build(PROD);
  const cdk = resourcesOfType(t.data.toJSON(), 'AWS::DynamoDB::GlobalTable').map(([, p]) => p);

  it('mismas tablas, claves, índices y TTL que lib/data-stack.ts', () => {
    expect(cdk).toHaveLength(TABLES.length);
    for (const schema of TABLES) {
      const input = createTableInput('af-prod', schema);
      const p = cdk.find((x) => x.TableName === input.TableName);
      expect(p, input.TableName).toBeDefined();
      expect(p!.KeySchema).toEqual(input.KeySchema);
      const defs = (p!.AttributeDefinitions as Array<{ AttributeName: string; AttributeType: string }>).slice().sort((a, b) => a.AttributeName.localeCompare(b.AttributeName));
      expect(defs).toEqual(input.AttributeDefinitions!.slice().sort((a, b) => a.AttributeName!.localeCompare(b.AttributeName!)));
      const gsis = (p!.GlobalSecondaryIndexes as Array<{ IndexName: string; KeySchema: unknown }> | undefined) ?? [];
      expect(gsis.map((g) => ({ IndexName: g.IndexName, KeySchema: g.KeySchema }))).toEqual(
        (input.GlobalSecondaryIndexes ?? []).map((g) => ({ IndexName: g.IndexName, KeySchema: g.KeySchema })),
      );
      const ttl = p!.TimeToLiveSpecification as { Enabled?: boolean; AttributeName?: string } | undefined;
      expect(Boolean(ttl?.Enabled), `${input.TableName} TTL`).toBe(schema.ttl);
    }
  });

  it('las variables AF_TABLE_* son las que usa el api-stack', () => {
    const env = tableEnv('af-prod');
    expect(env.AF_TABLE_PURCHASES).toBe('af-prod-purchases');
    expect(env.AF_TABLE_RATE_LIMITS).toBe('af-prod-rate_limits');
    expect(Object.keys(env)).toHaveLength(10);
  });
});

describe('servidor HTTP', () => {
  let base = '';
  let token = '';
  let foreignToken = '';
  const seen: HttpEvent[] = [];
  const close: Array<() => void> = [];

  beforeAll(async () => {
    const { publicKey, privateKey } = await generateKeyPair('RS256');
    const jwk = { ...(await exportJWK(publicKey)), kid: 'k1', alg: 'RS256' };
    const keys = createLocalJWKSet({ keys: [jwk] });
    const sign = (aud: string) =>
      new SignJWT({ firebase: { sign_in_provider: 'anonymous' } })
        .setProtectedHeader({ alg: 'RS256', kid: 'k1' })
        .setIssuer(`https://securetoken.google.com/${aud}`)
        .setAudience(aud)
        .setSubject('uidABC123')
        .setIssuedAt()
        .setExpirationTime('1h')
        .sign(privateKey);
    token = await sign(PROJECT);
    foreignToken = await sign('otro-proyecto');

    const echo = (e: HttpEvent) => {
      seen.push(e);
      return Promise.resolve({ statusCode: 200, headers: { 'content-type': 'application/json; charset=utf-8' }, body: JSON.stringify({ ok: true }) });
    };
    const routes: RouteSpec[] = contract.operations.map((op) => ({
      method: op.method as 'GET' | 'POST',
      path: op.path,
      auth: op.auth as 'firebase' | 'none',
      throttle: op.throttle as 'default' | 'delete',
      handler: echo,
    }));
    const app = createApp({
      routes,
      idTokens: firebaseIdTokenVerifier(PROJECT, keys),
      throttle: { default: { rateLimit: 50, burstLimit: 100 }, delete: { rateLimit: 2, burstLimit: 5 } },
      corsOrigins: ['https://tintalu.com'],
      health: () => Promise.resolve({ ok: true, detail: { env: 'test' } }),
      log: () => undefined,
    });
    const server = createServer(app);
    await new Promise<void>((r) => server.listen(0, '127.0.0.1', () => r()));
    base = `http://127.0.0.1:${(server.address() as AddressInfo).port}`;
    close.push(() => server.close());
  });
  afterAll(() => close.forEach((c) => c()));

  it('cada operación del contrato tiene ruta', async () => {
    for (const op of contract.operations) {
      const res = await fetch(`${base}${op.path}`, { method: op.method, headers: { authorization: `Bearer ${token}` }, body: op.method === 'POST' ? '{}' : undefined });
      expect(res.status, `${op.method} ${op.path}`).not.toBe(404);
    }
  });

  it('401 con el cuerpo de API Gateway sin token, con token de otro proyecto o con basura', async () => {
    for (const auth of [undefined, `Bearer ${foreignToken}`, 'Bearer x.y.z']) {
      const res = await fetch(`${base}/v1/purchases/verify`, { method: 'POST', headers: auth ? { authorization: auth } : {}, body: '{}' });
      expect(res.status).toBe(401);
      expect(await res.json()).toEqual({ message: 'Unauthorized' });
    }
  });

  it('pasa los claims como el autorizador JWT y el routeKey', async () => {
    seen.length = 0;
    const res = await fetch(`${base}/v1/account/code`, { method: 'POST', headers: { authorization: `Bearer ${token}` } });
    expect(res.status).toBe(200);
    expect(res.headers.get('date')).toBeTruthy();
    expect(seen[0].routeKey).toBe('POST /v1/account/code');
    expect(seen[0].requestContext.authorizer?.jwt?.claims?.sub).toBe('uidABC123');
  });

  it('la consulta llega intacta (firma del SSV) y parseada', async () => {
    seen.length = 0;
    const raw = 'ad_network=5450213213286189855&custom_data=rv_hint%7Cn%2B1&user_id=u&signature=MEUCIQ%3D%3D&key_id=1';
    const res = await fetch(`${base}/v1/ssv?${raw}`);
    expect(res.status).toBe(200);
    expect(seen[0].rawQueryString).toBe(raw);
    expect(seen[0].queryStringParameters?.custom_data).toBe('rv_hint|n+1');
    expect(seen[0].requestContext.authorizer).toBeUndefined();
  });

  it('404 fuera del contrato, 413 con cuerpo enorme y /healthz', async () => {
    expect((await fetch(`${base}/v1/nada`)).status).toBe(404);
    expect((await fetch(`${base}/v1/account/delete-request`, { method: 'POST', body: 'x'.repeat(70 * 1024) })).status).toBe(413);
    const h = await fetch(`${base}/healthz`);
    expect(h.status).toBe(200);
    expect(await h.json()).toMatchObject({ ok: true });
  });

  it('CORS solo para tintalu.com y solo en el borrado por web', async () => {
    const pre = await fetch(`${base}/v1/account/delete-confirm`, { method: 'OPTIONS', headers: { origin: 'https://tintalu.com' } });
    expect(pre.status).toBe(204);
    expect(pre.headers.get('access-control-allow-origin')).toBe('https://tintalu.com');
    const bad = await fetch(`${base}/v1/account/delete-confirm`, { method: 'OPTIONS', headers: { origin: 'https://malo.example' } });
    expect(bad.status).toBe(403);
    const app = await fetch(`${base}/v1/account/code`, { method: 'POST', headers: { origin: 'https://tintalu.com', authorization: `Bearer ${token}` } });
    expect(app.headers.get('access-control-allow-origin')).toBeNull();
  });
});

describe('piezas', () => {
  it('cubeta de fichas: ráfaga y recarga', () => {
    let t = 0;
    const b = new TokenBucket({ rateLimit: 2, burstLimit: 5 }, () => t);
    expect(Array.from({ length: 6 }, () => b.take())).toEqual([true, true, true, true, true, false]);
    t = 500;
    expect(b.take()).toBe(true);
    expect(b.take()).toBe(false);
  });

  it('próxima 03:00 UTC', () => {
    expect(msUntilUtcHour(Date.UTC(2026, 11, 7, 2, 0), 3)).toBe(3600_000);
    expect(msUntilUtcHour(Date.UTC(2026, 11, 7, 3, 0), 3)).toBe(24 * 3600_000);
    expect(msUntilUtcHour(Date.UTC(2026, 11, 7, 4, 0), 3)).toBe(23 * 3600_000);
  });

  it('reintentos: 2 y luego falla', async () => {
    let n = 0;
    await expect(withRetries(() => { n++; return Promise.reject(new Error('x')); }, 2, 1, () => Promise.resolve())).rejects.toThrow('x');
    expect(n).toBe(3);
  });

  it('secretos en archivo: lee, recorta y no filtra la ruta', async () => {
    const dir = mkdtempSync(path.join(tmpdir(), 'af-sec-'));
    try {
      const f = path.join(dir, 'play.json');
      writeFileSync(f, '{"type":"service_account"}\n');
      const s = new FileSecretSource();
      expect(await s.get(f)).toBe('{"type":"service_account"}');
      await expect(s.get(path.join(dir, 'no.json'))).rejects.toThrow(/ENOENT/);
      await expect(s.get(path.join(dir, 'no.json'))).rejects.not.toThrow(dir);
    } finally {
      rmSync(dir, { recursive: true, force: true });
    }
  });

  it('barrido: borra solo lo vencido de las tablas con TTL', async () => {
    const m = mockClient(DynamoDBDocumentClient);
    try {
      m.on(ScanCommand).callsFake((i: { TableName: string }) =>
        Promise.resolve({ Items: i.TableName === 'af-prod-rate_limits' ? [{ key: 'a' }, { key: 'b' }] : [] }),
      );
      m.on(DeleteCommand).resolves({});
      const ddb = DynamoDBDocumentClient.from(new DynamoDBClient({ region: 'sa-east-1', credentials: { accessKeyId: 't', secretAccessKey: 't' } }));
      const out = await sweepExpired(ddb, 'af-prod', Date.UTC(2026, 11, 7));
      expect(out.rate_limits).toBe(2);
      expect(Object.keys(out)).not.toContain('purchases');
      const deletes = m.commandCalls(DeleteCommand).map((c) => c.args[0].input);
      expect(deletes.every((d) => d.ConditionExpression === '#t < :now')).toBe(true);
    } finally {
      m.restore();
    }
  });
});
