// Variante de Cloudflare Pages de la web (docs/dev/backend-mac-mini.md §5): el mismo sitio con dominio, `_headers` con
// las cabeceras de CloudFront, la Function de /r igual que la CloudFront Function y config.json contra la API de otro
// origen.
import { readFileSync } from 'node:fs';
import * as path from 'node:path';
import { runInNewContext } from 'node:vm';
import { describe, expect, it } from 'vitest';
import { loadConfig } from '../../lib/config.ts';
import { INFRA_ROOT } from '../../lib/paths.ts';
import { indexRewriteCode, WEB_CSP, WEB_RUNTIME_CONFIG_FILE } from '../../lib/web-stack.ts';
import { PAGES_DEFAULTS, PAGES_FUNCTION_ROUTES, fileForPath, renderPagesSite, renderSite } from '../../web/build.ts';
import { onRequest, shareResponse } from '../../web/pages/functions/r.ts';
import { resolveWebConfig } from '../../web/src/browser/delete-flow.ts';
import { SHARE_REDIRECT_IOS } from '../../web/src/share-redirect.ts';
import { LANGS, PAGES } from '../../web/src/site.ts';

const site = renderPagesSite();

/** `_headers` → patrón → cabeceras. */
function parseHeaders(file: string): Map<string, Map<string, string>> {
  const rules = new Map<string, Map<string, string>>();
  let current: Map<string, string> | undefined;
  for (const line of file.split('\n')) {
    if (line.trim() === '' || line.startsWith('#')) continue;
    if (!line.startsWith(' ')) {
      current = new Map();
      rules.set(line.trim(), current);
    } else {
      const i = line.indexOf(':');
      current!.set(line.slice(0, i).trim(), line.slice(i + 1).trim());
    }
  }
  return rules;
}

describe('variante de Cloudflare Pages', () => {
  it('es el sitio con dominio de prod (canonical absolutos, robots.txt que indexa) más _headers, _routes.json y config.json', () => {
    expect(PAGES_DEFAULTS).toEqual({ origin: 'https://tintalu.com', apiBase: 'https://api.tintalu.com', indexable: true });
    const withDomain = renderSite({ origin: PAGES_DEFAULTS.origin, indexable: true });
    expect([...site.keys()].filter((f) => !withDomain.has(f)).sort()).toEqual(['_headers', '_routes.json', 'config.json']);
    for (const [f, content] of withDomain) expect(site.get(f), f).toBe(content);
    expect(site.get('index.html')).toContain('<link rel="canonical" href="https://tintalu.com/">');
    expect(site.get('robots.txt')).toBe('User-agent: *\nAllow: /\n');
  });

  it('app-ads.txt, robots.txt y config.json en la raíz; cada página en <carpeta>/index.html (Pages sirve la carpeta)', () => {
    for (const f of ['app-ads.txt', 'robots.txt', WEB_RUNTIME_CONFIG_FILE]) expect(site.has(f), f).toBe(true);
    for (const page of PAGES) {
      for (const lang of LANGS) {
        expect(page.path[lang], `${page.id} ${lang}`).toMatch(/\/$/);
        expect(site.has(fileForPath(page.path[lang])), page.path[lang]).toBe(true);
      }
    }
  });

  it('config.json activa el borrado por web contra https://api.tintalu.com', () => {
    const config = JSON.parse(site.get(WEB_RUNTIME_CONFIG_FILE)!) as unknown;
    expect(config).toEqual({ deleteEnabled: true, apiBase: 'https://api.tintalu.com' });
    expect(resolveWebConfig(config)).toEqual({ kind: 'enabled', apiBase: 'https://api.tintalu.com' });
  });

  it('_headers: las cabeceras de CloudFront, con connect-src hacia la API', () => {
    const rules = parseHeaders(site.get('_headers')!);
    const all = rules.get('/*')!;
    expect(all.get('Content-Security-Policy')).toBe(WEB_CSP.replace("connect-src 'self'", "connect-src 'self' https://api.tintalu.com"));
    expect(all.get('Content-Security-Policy')).not.toMatch(/unsafe-inline|unsafe-eval|\*/);
    expect(all.get('Strict-Transport-Security')).toBe('max-age=63072000; includeSubDomains');
    expect(all.get('X-Frame-Options')).toBe('DENY');
    expect(all.get('X-Content-Type-Options')).toBe('nosniff');
    expect(all.get('Referrer-Policy')).toBe('strict-origin-when-cross-origin');
    expect(all.get('X-XSS-Protection')).toBe('0');
    expect(all.get('Permissions-Policy')).toBe('camera=(), microphone=(), geolocation=(), payment=(), usb=()');
    expect(all.get('Cross-Origin-Opener-Policy')).toBe('same-origin');
    // Prod se indexa en tintalu.com, pero nunca en *.pages.dev (producción ni vistas previas).
    expect(all.has('X-Robots-Tag')).toBe(false);
    expect(rules.get('https://:project.pages.dev/*')?.get('X-Robots-Tag')).toBe('noindex, nofollow');
    expect(rules.get('https://:version.:project.pages.dev/*')?.get('X-Robots-Tag')).toBe('noindex, nofollow');
  });

  it('sin indexar (--no-index), X-Robots-Tag en todas las rutas y robots.txt que no deja', () => {
    const dev = renderPagesSite({ ...PAGES_DEFAULTS, indexable: false });
    const rules = parseHeaders(dev.get('_headers')!);
    expect(rules.get('/*')?.get('X-Robots-Tag')).toBe('noindex, nofollow');
    expect(dev.get('robots.txt')).toBe('User-agent: *\nDisallow: /\n');
  });

  it('rechaza una base de la API que no sea un origen https', () => {
    for (const apiBase of ['http://api.tintalu.com', 'https://api.tintalu.com/', '']) {
      expect(() => renderPagesSite({ ...PAGES_DEFAULTS, apiBase }), apiBase).toThrow();
    }
  });

  it('_routes.json: la Function solo corre en /r y /r/', () => {
    expect(JSON.parse(site.get('_routes.json')!)).toEqual({ version: 1, include: [...PAGES_FUNCTION_ROUTES], exclude: [] });
    expect(PAGES_FUNCTION_ROUTES).toEqual(['/r', '/r/']);
  });
});

// /r en Pages frente a la CloudFront Function, con los mismos agentes de usuario.
type CfResult = { statusCode?: number; headers?: Record<string, { value: string }> };

const ANDROID_UA = 'Mozilla/5.0 (Linux; Android 16; SM-S938B) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0 Mobile Safari/537.36';
const IPHONE_UA = 'Mozilla/5.0 (iPhone; CPU iPhone OS 18_1 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/18.1 Mobile/15E148 Safari/604.1';
const IPAD_UA = 'Mozilla/5.0 (iPad; CPU OS 17_0 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/17.0 Mobile/15E148 Safari/604.1';
const DESKTOP_UA = 'Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0 Safari/537.36';
const PKG = 'com.example.game';

function cloudFront(packageName: string | undefined, ua: string | undefined, uri = '/r'): CfResult {
  const config = loadConfig({
    tryGetContext: (k) => (k === 'env' ? 'prod' : k === 'packageName' ? packageName : k === 'noDomain' || k === 'webOnly' ? 'true' : undefined),
  });
  const handler = runInNewContext(`${indexRewriteCode(config)}\nhandler;`) as (e: unknown) => CfResult;
  return handler({ request: { uri, headers: ua === undefined ? {} : { 'user-agent': { value: ua } } } });
}

function pages(packageName: string | undefined, ua: string | undefined, url = 'https://tintalu.com/r'): Response {
  const headers: Record<string, string> = ua === undefined ? {} : { 'user-agent': ua };
  return shareResponse(new Request(url, { headers }), packageName === undefined ? {} : { AF_PACKAGE_NAME: packageName });
}

describe('/r en Cloudflare Pages (D-070)', () => {
  it('Android, escritorio y sin agente: a la ficha de Play con el UTM, como CloudFront', () => {
    for (const ua of [ANDROID_UA, DESKTOP_UA, undefined]) {
      const r = pages(PKG, ua);
      expect(r.status, ua).toBe(302);
      expect(r.headers.get('location'), ua).toBe(
        'https://play.google.com/store/apps/details?id=com.example.game&referrer=utm_source%3Dshare%26utm_medium%3Dreto%26utm_campaign%3Ddaily',
      );
      expect(r.headers.get('location'), ua).toBe(cloudFront(PKG, ua).headers!.location.value);
    }
  });

  it('iPhone e iPad: a la portada, nunca a Play', () => {
    for (const ua of [IPHONE_UA, IPAD_UA]) {
      expect(pages(PKG, ua).headers.get('location'), ua).toBe(SHARE_REDIRECT_IOS);
      expect(cloudFront(PKG, ua).headers!.location.value, ua).toBe(SHARE_REDIRECT_IOS);
    }
  });

  it('sin AF_PACKAGE_NAME o con un paquete no válido, a la portada', () => {
    expect(pages(undefined, ANDROID_UA).headers.get('location')).toBe('/');
    expect(cloudFront(undefined, ANDROID_UA).headers!.location.value).toBe('/');
    for (const bad of ['', 'evil.example/x', 'https://evil.example', 'Com.Example']) {
      expect(pages(bad, ANDROID_UA).headers.get('location'), bad).toBe('/');
    }
  });

  it('las mismas cabeceras de caché que CloudFront, también en /r/ y por onRequest', () => {
    const cf = cloudFront(PKG, ANDROID_UA, '/r/');
    const r = onRequest({ request: new Request('https://tintalu.com/r/', { headers: { 'user-agent': ANDROID_UA } }), env: { AF_PACKAGE_NAME: PKG } });
    expect(r.status).toBe(cf.statusCode);
    expect(r.headers.get('location')).toBe(cf.headers!.location.value);
    expect(r.headers.get('cache-control')).toBe(cf.headers!['cache-control'].value);
    expect(r.headers.get('vary')).toBe(cf.headers!.vary.value);
  });

  it('el código de la Function y de la lógica común no escriben el paquete de la marca', () => {
    for (const f of ['web/pages/functions/r.ts', 'web/src/share-redirect.ts']) {
      expect(readFileSync(path.join(INFRA_ROOT, f), 'utf8').toLowerCase(), f).not.toMatch(/tintal|parallext/);
    }
  });
});
