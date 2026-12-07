// Modo reenvío de la API de AWS (-c forwardApiTo): las versiones instaladas, con el host execute-api compilado,
// siguen funcionando contra el servidor nuevo (Mac mini; docs/dev/backend-mac-mini.md).
import { describe, expect, it } from 'vitest';
import { loadConfig } from '../../lib/config.ts';
import contract from '../../contracts/v1/index.json' with { type: 'json' };
import { build, PROD, resourcesOfType } from '../helpers.ts';

const ctx = (c: Record<string, string>) => ({ tryGetContext: (k: string) => c[k] });

describe('api-stack en modo reenvío', () => {
  const { t } = build({ ...PROD, forwardApiTo: 'https://api.tintalu.com' });
  const api = t.api.toJSON();

  it('cada ruta del contrato reenvía al mismo camino del nuevo origen, sin autorizador', () => {
    const routes = resourcesOfType(api, 'AWS::ApiGatewayV2::Route').map(([, p]) => p);
    expect(routes).toHaveLength(contract.operations.length);
    for (const r of routes) expect(r.AuthorizationType).toBe('NONE');
    const integrations = resourcesOfType(api, 'AWS::ApiGatewayV2::Integration').map(([, p]) => p);
    expect(integrations).toHaveLength(contract.operations.length);
    for (const i of integrations) expect(i.IntegrationType).toBe('HTTP_PROXY');
    const uris = integrations.map((i) => i.IntegrationUri).sort();
    expect(uris).toEqual(contract.operations.map((o) => `https://api.tintalu.com${o.path}`).sort());
  });

  it('sin el job programado (corre en el servidor nuevo)', () => {
    expect(resourcesOfType(api, 'AWS::Scheduler::Schedule')).toHaveLength(0);
  });

  it('sin reenvío, la API normal sigue igual', () => {
    const normal = build(PROD).t.api.toJSON();
    expect(resourcesOfType(normal, 'AWS::Scheduler::Schedule')).toHaveLength(1);
    const integrations = resourcesOfType(normal, 'AWS::ApiGatewayV2::Integration').map(([, p]) => p);
    expect(integrations.every((i) => i.IntegrationType === 'AWS_PROXY')).toBe(true);
  });

  it('valida el origen', () => {
    for (const bad of ['http://api.tintalu.com', 'https://api.tintalu.com/', 'https://api.tintalu.com/v1']) {
      expect(() => loadConfig(ctx({ ...PROD, forwardApiTo: bad }))).toThrow(/forwardApiTo/);
    }
  });
});
