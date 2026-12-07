// Lectura de secretos de Secrets Manager con caché corta (los carga el dueño con put-secret-value;
// infra/README.md). El valor nunca se registra.
import { readFileSync } from 'node:fs';
import { GetSecretValueCommand, SecretsManagerClient } from '@aws-sdk/client-secrets-manager';
import { ConfigError, UpstreamError } from './errors.ts';

export interface SecretSource {
  /** Valor de texto del secreto `arn`. */
  get(arn: string): Promise<string>;
}

const TTL_MS = 5 * 60_000;

export class SecretsManagerSource implements SecretSource {
  private readonly cache = new Map<string, { value: string; until: number }>();
  private readonly client: SecretsManagerClient;
  private readonly now: () => number;

  constructor(client?: SecretsManagerClient, now: () => number = Date.now) {
    this.client = client ?? new SecretsManagerClient({ maxAttempts: 3 });
    this.now = now;
  }

  async get(arn: string): Promise<string> {
    const hit = this.cache.get(arn);
    if (hit && hit.until > this.now()) return hit.value;
    let value: string | undefined;
    try {
      const out = await this.client.send(new GetSecretValueCommand({ SecretId: arn }));
      value = out.SecretString;
    } catch (e) {
      throw new UpstreamError('secretsmanager', e instanceof Error ? e.name : 'error');
    }
    if (!value) throw new ConfigError('El secreto no tiene valor de texto.');
    this.cache.set(arn, { value, until: this.now() + TTL_MS });
    return value;
  }
}

/**
 * Secretos en archivos (servidor propio, `infra/server/`): el «ARN» es la ruta del archivo, montado como secreto de
 * Docker con permisos 600 fuera del repositorio. Misma caché de 5 minutos, para que rotar una clave no exija reiniciar.
 */
export class FileSecretSource implements SecretSource {
  private readonly cache = new Map<string, { value: string; until: number }>();
  private readonly read: (path: string) => string;
  private readonly now: () => number;

  constructor(read: (path: string) => string = (p) => readFileSync(p, 'utf8'), now: () => number = Date.now) {
    this.read = read;
    this.now = now;
  }

  get(path: string): Promise<string> {
    const hit = this.cache.get(path);
    if (hit && hit.until > this.now()) return Promise.resolve(hit.value);
    let value: string;
    try {
      value = this.read(path).trim();
    } catch (e) {
      // Sin la ruta en el error: no hace falta para operar y no se registra nada del secreto.
      return Promise.reject(new ConfigError(`No se pudo leer el archivo del secreto (${e instanceof Error && 'code' in e ? String(e.code) : 'error'}).`));
    }
    if (!value) return Promise.reject(new ConfigError('El secreto no tiene valor de texto.'));
    this.cache.set(path, { value, until: this.now() + TTL_MS });
    return Promise.resolve(value);
  }
}
