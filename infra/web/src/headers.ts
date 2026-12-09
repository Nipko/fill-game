// Cabeceras de seguridad de la web pública: una sola fuente para CloudFront (lib/web-stack.ts, ResponseHeadersPolicy)
// y para Cloudflare Pages (el `_headers` que escribe web/build.ts en la variante de Pages). Sin dependencias.

/** CSP de la web estática: nada de terceros. `connect` añade orígenes para la API (Pages); sin él, solo el mismo origen. */
export function webCsp(connect: readonly string[] = []): string {
  return [
    "default-src 'self'",
    "script-src 'self'",
    "style-src 'self'",
    "img-src 'self' data:",
    "font-src 'self'",
    ["connect-src 'self'", ...connect].join(' '),
    "object-src 'none'",
    "base-uri 'self'",
    "form-action 'self'",
    "frame-ancestors 'none'",
    'upgrade-insecure-requests',
  ].join('; ');
}

/** HSTS: 2 años con subdominios, sin preload (como la política de CloudFront). */
export const HSTS_MAX_AGE_DAYS = 730;
export const PERMISSIONS_POLICY = 'camera=(), microphone=(), geolocation=(), payment=(), usb=()';
export const ROBOTS_NOINDEX = 'noindex, nofollow';

/** Las cabeceras de seguridad, en el orden en que las escribe CloudFront. */
export function securityHeaders(connect: readonly string[] = []): ReadonlyArray<readonly [string, string]> {
  return [
    ['Content-Security-Policy', webCsp(connect)],
    ['X-Content-Type-Options', 'nosniff'],
    ['X-Frame-Options', 'DENY'],
    ['Referrer-Policy', 'strict-origin-when-cross-origin'],
    ['Strict-Transport-Security', `max-age=${HSTS_MAX_AGE_DAYS * 86400}; includeSubDomains`],
    ['X-XSS-Protection', '0'],
    ['Permissions-Policy', PERMISSIONS_POLICY],
    ['Cross-Origin-Opener-Policy', 'same-origin'],
  ];
}

/**
 * `_headers` de Cloudflare Pages: las cabeceras de seguridad en todas las rutas y `X-Robots-Tag` como CloudFront (solo
 * se indexa prod con dominio). Aunque se indexe, las URL de `*.pages.dev` (producción y vistas previas) nunca: el mismo
 * sitio no debe salir dos veces en los buscadores. Pages no aplica `_headers` a las respuestas de las Functions (/r).
 */
export function pagesHeadersFile(opts: { readonly connect: readonly string[]; readonly indexable: boolean }): string {
  const block = (pattern: string, headers: ReadonlyArray<readonly [string, string]>): string =>
    [pattern, ...headers.map(([k, v]) => `  ${k}: ${v}`)].join('\n');
  const all = [...securityHeaders(opts.connect)];
  if (!opts.indexable) all.push(['X-Robots-Tag', ROBOTS_NOINDEX]);
  const blocks = [block('/*', all)];
  if (opts.indexable) {
    for (const host of ['https://:project.pages.dev/*', 'https://:version.:project.pages.dev/*']) {
      blocks.push(block(host, [['X-Robots-Tag', ROBOTS_NOINDEX]]));
    }
  }
  return '# Generado por infra/web/build.ts (variante de Cloudflare Pages): no se edita a mano.\n' + blocks.join('\n\n') + '\n';
}
