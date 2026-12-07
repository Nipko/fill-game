// Servidor HTTP propio que hace de API Gateway para los mismos manejadores de functions/ (D-035, añadido de la Mac
// mini): rutas y autorización desde contracts/v1/index.json, evento con el formato 2.0 de API Gateway y límites por
// ruta. Sin paquetes nuevos: node:http y jose (ya aprobado).
import type { IncomingMessage, ServerResponse } from 'node:http';
import type { APIGatewayProxyStructuredResultV2 } from 'aws-lambda';
import type { HttpEvent, HttpHandler } from '../functions/shared/http.ts';
import type { IdTokenVerifier } from './auth.ts';
import { TokenBucket } from './throttle.ts';
import type { ThrottleConfig } from './throttle.ts';

/** Una operación del contrato v1 (los campos que usa el servidor). */
export interface RouteSpec {
  readonly method: 'GET' | 'POST';
  readonly path: string;
  readonly auth: 'firebase' | 'none';
  readonly throttle: 'default' | 'delete';
  readonly handler: HttpHandler;
}

export interface AppOptions {
  readonly routes: readonly RouteSpec[];
  readonly idTokens: IdTokenVerifier;
  readonly throttle: { readonly default: ThrottleConfig; readonly delete: ThrottleConfig };
  /** `GET /healthz`: 200 si devuelve true. Fuera del contrato. */
  readonly health: () => Promise<{ ok: boolean; detail: Record<string, unknown> }>;
  /** Orígenes del navegador admitidos en las rutas sin sesión del borrado por web (Cloudflare Pages). */
  readonly corsOrigins?: readonly string[];
  readonly now?: () => number;
  readonly log?: (line: Record<string, unknown>) => void;
}

/** Tope del cuerpo que se lee: el de las funciones (MAX_BODY_BYTES, 16 KiB) con margen; más grande, 413. */
export const MAX_REQUEST_BYTES = 64 * 1024;

/** Rutas del borrado por web, las únicas que llama un navegador (web en Cloudflare Pages, otro origen). */
const CORS_PATHS = new Set(['/v1/account/delete-request', '/v1/account/delete-confirm']);

/** Respuestas propias de API Gateway (no del contrato), con el mismo cuerpo, para que el cliente no note el cambio. */
const gateway = (status: number, message: string): APIGatewayProxyStructuredResultV2 => ({
  statusCode: status,
  headers: { 'content-type': 'application/json' },
  body: JSON.stringify({ message }),
});

export function createApp(opts: AppOptions): (req: IncomingMessage, res: ServerResponse) => void {
  const now = opts.now ?? Date.now;
  const log = opts.log ?? ((l) => console.log(JSON.stringify(l)));
  const byKey = new Map<string, RouteSpec>();
  const buckets = new Map<string, TokenBucket>();
  for (const r of opts.routes) {
    const key = `${r.method} ${r.path}`;
    byKey.set(key, r);
    buckets.set(key, new TokenBucket(r.throttle === 'delete' ? opts.throttle.delete : opts.throttle.default, now));
  }
  const cors = new Set(opts.corsOrigins ?? []);

  const handle = async (req: IncomingMessage, res: ServerResponse): Promise<void> => {
    const started = now();
    const url = req.url ?? '/';
    const q = url.indexOf('?');
    const rawPath = q < 0 ? url : url.slice(0, q);
    const rawQueryString = q < 0 ? '' : url.slice(q + 1);
    const method = (req.method ?? 'GET').toUpperCase();
    const origin = typeof req.headers.origin === 'string' ? req.headers.origin : undefined;
    const corsHeaders: Record<string, string> =
      origin && cors.has(origin) && CORS_PATHS.has(rawPath)
        ? { 'access-control-allow-origin': origin, vary: 'Origin' }
        : {};

    let result: APIGatewayProxyStructuredResultV2;
    let routeKey = '-';
    if (method === 'GET' && rawPath === '/healthz') {
      const h = await opts.health();
      result = { statusCode: h.ok ? 200 : 503, headers: { 'content-type': 'application/json', 'cache-control': 'no-store' }, body: JSON.stringify({ ok: h.ok, ...h.detail }) };
    } else if (method === 'OPTIONS' && CORS_PATHS.has(rawPath)) {
      // Preflight del navegador: solo para los orígenes admitidos.
      result = corsHeaders['access-control-allow-origin']
        ? {
            statusCode: 204,
            headers: {
              'access-control-allow-methods': 'POST',
              'access-control-allow-headers': 'content-type',
              'access-control-max-age': '600',
            },
          }
        : gateway(403, 'Forbidden');
    } else {
      routeKey = `${method} ${rawPath}`;
      const route = byKey.get(routeKey);
      if (!route) {
        routeKey = 'unmatched';
        result = gateway(404, 'Not Found');
      } else if (!buckets.get(routeKey)!.take()) {
        result = gateway(429, 'Too Many Requests');
      } else {
        const body = await readBody(req);
        if (body === null) {
          result = gateway(413, 'Request Entity Too Large');
        } else {
          let claims: Record<string, string> | null = null;
          if (route.auth === 'firebase') {
            const h = req.headers.authorization;
            claims = await opts.idTokens.verify(typeof h === 'string' ? h : undefined);
          }
          if (route.auth === 'firebase' && !claims) {
            result = gateway(401, 'Unauthorized');
          } else {
            const event = toEvent({ routeKey, rawPath, rawQueryString, headers: req.headers, body, claims, nowMs: now() });
            result = await route.handler(event);
          }
        }
      }
    }

    const status = result.statusCode ?? 200;
    res.writeHead(status, { ...stringHeaders(result.headers), ...corsHeaders });
    res.end(result.body ?? '');
    // Como los logs de acceso de API Gateway: sin UID, cabeceras ni consulta. El chequeo de salud no se registra.
    if (rawPath !== '/healthz') log({ msg: 'access', route: routeKey, status, latency_ms: now() - started });
  };

  return (req, res) => {
    handle(req, res).catch((e: unknown) => {
      log({ msg: 'server_error', err: e instanceof Error ? e.name : typeof e });
      if (!res.headersSent) res.writeHead(500, { 'content-type': 'application/json' });
      res.end(JSON.stringify({ message: 'Internal Server Error' }));
    });
  };
}

function stringHeaders(h: APIGatewayProxyStructuredResultV2['headers']): Record<string, string> {
  const out: Record<string, string> = {};
  for (const [k, v] of Object.entries(h ?? {})) out[k] = String(v);
  return out;
}

/** Lee el cuerpo como texto UTF-8; null si pasa de MAX_REQUEST_BYTES. */
async function readBody(req: IncomingMessage): Promise<string | null> {
  const chunks: Buffer[] = [];
  let size = 0;
  for await (const chunk of req as AsyncIterable<Buffer>) {
    size += chunk.length;
    if (size > MAX_REQUEST_BYTES) return null;
    chunks.push(chunk);
  }
  return Buffer.concat(chunks).toString('utf8');
}

export interface EventInput {
  readonly routeKey: string;
  readonly rawPath: string;
  /** La consulta tal cual llegó: el SSV de AdMob firma estos bytes. */
  readonly rawQueryString: string;
  readonly headers: IncomingMessage['headers'];
  readonly body: string;
  readonly claims: Record<string, string> | null;
  readonly nowMs: number;
}

/** Evento con el formato 2.0 de API Gateway (HTTP API), solo con lo que leen las funciones. */
export function toEvent(i: EventInput): HttpEvent {
  const headers: Record<string, string> = {};
  for (const [k, v] of Object.entries(i.headers)) {
    if (v === undefined) continue;
    headers[k.toLowerCase()] = Array.isArray(v) ? v.join(',') : v;
  }
  let queryStringParameters: Record<string, string> | undefined;
  if (i.rawQueryString) {
    queryStringParameters = {};
    for (const [k, v] of new URLSearchParams(i.rawQueryString)) {
      // API Gateway junta los repetidos con comas.
      queryStringParameters[k] = k in queryStringParameters ? `${queryStringParameters[k]},${v}` : v;
    }
  }
  const [method] = i.routeKey.split(' ');
  return {
    version: '2.0',
    routeKey: i.routeKey,
    rawPath: i.rawPath,
    rawQueryString: i.rawQueryString,
    headers,
    queryStringParameters,
    body: i.body === '' ? undefined : i.body,
    isBase64Encoded: false,
    requestContext: {
      accountId: 'local',
      apiId: 'local',
      domainName: headers.host ?? 'localhost',
      domainPrefix: 'local',
      http: { method: method ?? 'GET', path: i.rawPath, protocol: 'HTTP/1.1', sourceIp: '', userAgent: headers['user-agent'] ?? '' },
      requestId: `${i.nowMs.toString(36)}-${Math.random().toString(36).slice(2, 10)}`,
      routeKey: i.routeKey,
      stage: '$default',
      time: new Date(i.nowMs).toUTCString(),
      timeEpoch: i.nowMs,
      ...(i.claims ? { authorizer: { jwt: { claims: i.claims, scopes: [] } } } : {}),
    },
  } as HttpEvent;
}
