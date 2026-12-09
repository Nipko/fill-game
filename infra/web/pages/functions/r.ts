// Pages Function de /r (y /r/): el enlace de «Compartir» del Reto del río (D-070) en Cloudflare Pages. Hace lo mismo
// que la CloudFront Function de lib/web-stack.ts (la lógica es común: web/src/share-redirect.ts): Android y el resto, a
// la ficha de Google Play con el UTM; iPhone, iPad y iPod, a la portada. Sin dependencias: wrangler la empaqueta.
// El paquete llega por la variable `AF_PACKAGE_NAME` del proyecto de Pages (regla 6 de CLAUDE.md: nunca en el código);
// sin ella, a la portada. Solo corre en /r y /r/ (web/pages/dist/_routes.json); el resto es estático.
import { SHARE_CACHE_CONTROL, shareRedirectLocation } from '../../src/share-redirect.ts';

export interface ShareEnv {
  readonly AF_PACKAGE_NAME?: string;
}

/** Respuesta de /r para una petición: 302 al destino, con caché privada y `Vary: User-Agent`. */
export function shareResponse(request: Request, env: ShareEnv): Response {
  const target = shareRedirectLocation(request.headers.get('user-agent') ?? '', env.AF_PACKAGE_NAME);
  // Location relativa ('/') o absoluta (Play): como la de CloudFront. Response.redirect exigiría una URL absoluta.
  return new Response(null, {
    status: 302,
    headers: { location: target, 'cache-control': SHARE_CACHE_CONTROL, vary: 'User-Agent' },
  });
}

/** Punto de entrada de Pages (todos los métodos, como la CloudFront Function). */
export const onRequest = (context: { readonly request: Request; readonly env: ShareEnv }): Response =>
  shareResponse(context.request, context.env);
