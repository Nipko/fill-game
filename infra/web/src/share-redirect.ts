// /r, el enlace de «Compartir» del Reto del río (D-070): una sola fuente para la CloudFront Function
// (lib/web-stack.ts, indexRewriteCode) y la Pages Function (web/pages/functions/r.ts). Sin dependencias.
// El paquete de la app nunca se escribe aquí (regla 6 de CLAUDE.md): llega por contexto de CDK o por variable de Pages.

/** UTM del enlace de «Compartir» del Reto del río (D-070): fuente share, medio reto, campaña daily. */
export const SHARE_REFERRER = 'utm_source%3Dshare%26utm_medium%3Dreto%26utm_campaign%3Ddaily';

/**
 * Destino de `/r` en iPhone, iPad y iPod: nunca Play. TODO(dueño): cuando exista la ficha del App Store (iOS aún no está
 * publicado, D-067), decidir si va ahí; hasta entonces, la portada.
 * Nota: el iPad con iPadOS 13+ dice ser un Mac en el agente de usuario y no se puede distinguir: va a Play como un escritorio.
 */
export const SHARE_REDIRECT_IOS = '/';

/** Agentes de usuario de iOS (cadena de la expresión, para el código de la CloudFront Function). */
export const IOS_UA_PATTERN = 'iPhone|iPad|iPod';

/** Cabeceras de la redirección: depende del agente, así que caché privada corta y `Vary: User-Agent`. */
export const SHARE_CACHE_CONTROL = 'private, max-age=300';

const PACKAGE_RE = /^[a-z][a-z0-9_]*(\.[a-z][a-z0-9_]*)+$/;

/** Ficha de Google Play del paquete, con el UTM de D-070. Sin paquete válido, la portada. */
export function shareStoreTarget(packageName: string | undefined): string {
  if (packageName === undefined || !PACKAGE_RE.test(packageName)) return '/';
  return `https://play.google.com/store/apps/details?id=${encodeURIComponent(packageName)}&referrer=${SHARE_REFERRER}`;
}

/** Destino de `/r` según el agente de usuario: iOS a la portada; Android y el resto, a la ficha de Play. */
export function shareRedirectLocation(userAgent: string, packageName: string | undefined): string {
  return new RegExp(IOS_UA_PATTERN).test(userAgent) ? SHARE_REDIRECT_IOS : shareStoreTarget(packageName);
}
