// Web pública (infra/web/site): al día con su generador, enlaces internos, sin recursos externos, los 3 idiomas con
// las mismas páginas, lang, títulos y sin texto sin traducir.
import { existsSync, readdirSync } from 'node:fs';
import * as path from 'node:path';
import { describe, expect, it } from 'vitest';
import { MARKER_RE, OUT_DIR, diffSite, fileForPath, renderSite, robotsTxt } from '../../web/build.ts';
import type { Lang, PageDef } from '../../web/src/site.ts';
import { LANGS, NOT_FOUND_PATHS, PAGES, UI } from '../../web/src/site.ts';
import { WEB_RUNTIME_CONFIG_FILE } from '../../lib/web-stack.ts';

const site = renderSite();

function listFiles(dir: string, base = dir): string[] {
  const out: string[] = [];
  for (const e of readdirSync(dir, { withFileTypes: true })) {
    const full = path.join(dir, e.name);
    if (e.isDirectory()) out.push(...listFiles(full, base));
    else out.push(path.relative(base, full).split(path.sep).join('/'));
  }
  return out.sort();
}

function html(page: PageDef, lang: Lang): string {
  const content = site.get(fileForPath(page.path[lang]));
  if (content === undefined) throw new Error(`Falta ${page.id} en ${lang}`);
  return content;
}

function attrs(doc: string, attr: 'href' | 'src' | 'srcset'): string[] {
  return [...doc.matchAll(new RegExp(`\\s${attr}="([^"]*)"`, 'g'))].map((m) => m[1]);
}

function ids(doc: string): Set<string> {
  return new Set([...doc.matchAll(/\sid="([^"]+)"/g)].map((m) => m[1]));
}

function decode(s: string): string {
  return s
    .replace(/&quot;/g, '"')
    .replace(/&lt;/g, '<')
    .replace(/&gt;/g, '>')
    .replace(/&amp;/g, '&');
}

/** Bloques de texto visibles (encabezados, párrafos, celdas, elementos de lista, etiquetas y botones). */
function textBlocks(doc: string): string[] {
  const main = /<main[^>]*>([\s\S]*)<\/main>/.exec(doc)?.[1] ?? '';
  const blocks = [...main.matchAll(/<(h1|h2|h3|p|li|td|th|label|button|legend)\b[^>]*>([\s\S]*?)<\/\1>/g)].map((m) => m[2]);
  return blocks.map((b) => decode(b.replace(/<[^>]+>/g, '')).replace(/\s+/g, ' ').trim()).filter(Boolean);
}

function markers(doc: string): string[] {
  return [...doc.matchAll(MARKER_RE)].map((m) => m[0]).sort();
}

const HTML_FILES = [...site.keys()].filter((f) => f.endsWith('.html'));

describe('web/site', () => {
  it('está al día con web/build.ts (node web/build.ts lo regenera)', () => {
    expect(diffSite(site)).toEqual([]);
  });

  it('no incluye config.json: lo escribe el stack Web al desplegar', () => {
    expect(site.has(WEB_RUNTIME_CONFIG_FILE)).toBe(false);
    expect(existsSync(path.join(OUT_DIR, WEB_RUNTIME_CONFIG_FILE))).toBe(false);
  });

  it('los 3 idiomas tienen las mismas páginas, y no hay páginas sueltas', () => {
    const expected = [
      ...PAGES.flatMap((p) => LANGS.map((l) => fileForPath(p.path[l]))),
      ...LANGS.map((l) => NOT_FOUND_PATHS[l].slice(1)),
    ].sort();
    expect(HTML_FILES.sort()).toEqual(expected);
    expect(listFiles(OUT_DIR).filter((f) => f.endsWith('.html')).sort()).toEqual(expected);
    // La ruta canónica del borrado de 08 §11.
    expect(PAGES.find((p) => p.id === 'delete')?.path['es-419']).toBe('/tintalu/eliminar-cuenta/');
  });

  it('cada página tiene las mismas secciones y los mismos marcadores pendientes en los 3 idiomas', () => {
    for (const page of PAGES) {
      const es = html(page, 'es-419');
      for (const lang of LANGS) {
        const doc = html(page, lang);
        const sections = (d: string): string[] => [...d.matchAll(/<h2 id="([^"]+)"/g)].map((m) => m[1]);
        expect(sections(doc), `${page.id} ${lang}`).toEqual(sections(es));
        expect(markers(doc), `${page.id} ${lang}`).toEqual(markers(es));
        // D-057: el aviso de versión previa va justo en las páginas que aún tienen datos del dueño pendientes.
        expect(markers(doc).length > 0, `${page.id} ${lang}: aviso de versión previa`).toBe(page.draft);
        expect(doc.includes('<form id="delete-form"'), `${page.id} ${lang}`).toBe(page.id === 'delete');
      }
    }
  });

  it('404 por idioma: en la raíz y en las carpetas de en y pt-br, sin canonical, con noindex y enlace a su portada', () => {
    expect(NOT_FOUND_PATHS).toEqual({ 'es-419': '/404.html', en: '/en/404.html', 'pt-BR': '/pt-br/404.html' });
    const home = PAGES.find((p) => p.id === 'home')!;
    const titles = new Set<string>();
    for (const lang of LANGS) {
      const doc = site.get(NOT_FOUND_PATHS[lang].slice(1)) ?? '';
      const where = `404 ${lang}`;
      expect(NOT_FOUND_PATHS[lang].startsWith(home.path[lang]), `${where}: en la carpeta de su idioma`).toBe(true);
      expect(doc.startsWith('<!doctype html>\n<html lang="' + lang + '">'), where).toBe(true);
      expect(doc, where).toContain('<meta name="robots" content="noindex">');
      expect(doc, where).not.toMatch(/rel="(canonical|alternate)"/);
      expect(doc.match(/<h1[\s>]/g), where).toHaveLength(1);
      expect(doc, where).toContain(`<h1>${UI[lang].notFound.title}</h1>`);
      expect(doc, where).toContain(`<a href="${home.path[lang]}">${UI[lang].notFound.home}</a>`);
      for (const l of LANGS) expect(doc, where).toContain(`<a href="${home.path[l]}" hreflang="${l}" lang="${l}"`);
      titles.add(UI[lang].notFound.title);
    }
    expect(titles.size).toBe(LANGS.length);
    for (const key of ['title', 'description', 'body', 'home'] as const) {
      expect(new Set(LANGS.map((l) => UI[l].notFound[key])).size, key).toBe(LANGS.length);
    }
  });

  it('lang, título, descripción, un solo h1 y selector de idioma en cada página', () => {
    const titles = new Map<Lang, Set<string>>();
    for (const page of PAGES) {
      for (const lang of LANGS) {
        const doc = html(page, lang);
        const where = `${page.id} ${lang}`;
        expect(doc.startsWith('<!doctype html>\n<html lang="' + lang + '">'), where).toBe(true);
        const title = /<title>([^<]+)<\/title>/.exec(doc)?.[1] ?? '';
        expect(title, where).toContain(decode(page.title[lang]).split(' · ')[0]);
        expect(title, where).toMatch(/Tintalú/);
        const set = titles.get(lang) ?? new Set<string>();
        expect(set.has(title), `${where}: título repetido`).toBe(false);
        set.add(title);
        titles.set(lang, set);
        expect(doc, where).toMatch(/<meta name="description" content="[^"]{20,}">/);
        expect(doc.match(/<h1[\s>]/g), where).toHaveLength(1);
        for (const l of LANGS) {
          expect(doc, where).toContain(`<link rel="alternate" hreflang="${l}" href="${page.path[l]}">`);
          expect(doc, where).toContain(`<a href="${page.path[l]}" hreflang="${l}" lang="${l}"`);
        }
        expect(doc, where).toContain(`aria-current="page">${UI[lang].langName}</a>`);
        expect(doc.includes(UI[lang].draft), where).toBe(page.draft);
        expect(doc, where).toContain('<main id="main"');
      }
    }
  });

  it('sin texto sin traducir: ningún bloque largo se repite igual entre idiomas', () => {
    // Nombres propios y citas que son iguales en todos los idiomas.
    const allowed = new Set([
      'Baloo 2 · The Baloo 2 Project Authors.',
      'Nunito · The Nunito Project Authors.',
      'Google Play Billing Library.',
      'Unity Mobile Notifications.',
      'Google Analytics para Firebase', // nombre del producto en español y en portugués
    ]);
    for (const page of PAGES) {
      const blocks = new Map<Lang, Set<string>>(
        LANGS.map((l) => [l, new Set(textBlocks(html(page, l)).map((b) => b.replace(MARKER_RE, '').replace(/\s+/g, ' ').trim()))]),
      );
      for (const a of LANGS) {
        for (const b of LANGS) {
          if (a >= b) continue;
          const shared = [...(blocks.get(a) ?? [])].filter((t) => t.length >= 25 && !allowed.has(t) && blocks.get(b)?.has(t));
          expect(shared, `${page.id}: ${a} y ${b}`).toEqual([]);
        }
      }
    }
    // Los textos de la plantilla también son distintos por idioma.
    for (const key of ['skip', 'draft', 'draftDetail', 'footerDeveloper', 'independence'] as const) {
      expect(new Set(LANGS.map((l) => UI[l][key])).size, key).toBe(LANGS.length);
    }
    for (const key of Object.keys(UI['es-419'].deleteForm.msg) as Array<keyof typeof UI['es-419']['deleteForm']['msg']>) {
      expect(new Set(LANGS.map((l) => UI[l].deleteForm.msg[key])).size, key).toBe(LANGS.length);
    }
  });

  it('solo hay marcadores [[DATO DEL DUEÑO: …]] y [[ABOGADO: …]], resaltados, y ningún resto de borrador', () => {
    for (const f of HTML_FILES) {
      const doc = site.get(f) ?? '';
      const all = [...doc.matchAll(/\[\[[^\]]*\]\]/g)].map((m) => m[0]);
      for (const m of all) expect(m, f).toMatch(/^\[\[(DATO DEL DUEÑO|ABOGADO): [^\]]+\]\]$/);
      expect(doc.split('<mark class="pending">[[').length - 1, f).toBe(all.length);
      expect(doc, f).not.toMatch(/\[PENDIENTE|TODO|FIXME|\{\{/);
      // D-048: AUTOMATION AI S.A.S solo aparece como editora en Google Play, siempre junto al desarrollador y responsable.
      if (/AUTOMATION AI/i.test(doc)) {
        expect(doc, f).toMatch(/Parallext, LLC/);
        expect(doc, f).toMatch(/AUTOMATION AI S\.A\.S<\/strong>/);
      }
    }
  });

  it('todos los enlaces internos llevan a un archivo o a un id que existe', () => {
    const exists = (p: string): boolean => {
      const rel = p.replace(/^\//, '');
      if (p.endsWith('/')) return site.has(rel + 'index.html');
      return site.has(rel) || site.has(rel + '/index.html');
    };
    for (const f of HTML_FILES) {
      const doc = site.get(f) ?? '';
      for (const ref of [...attrs(doc, 'href'), ...attrs(doc, 'src')]) {
        if (/^(https?|mailto):/.test(ref)) continue;
        const [p, frag] = ref.split('#');
        if (p === '') {
          expect(ids(doc).has(frag), `${f}: #${frag}`).toBe(true);
          continue;
        }
        expect(p.startsWith('/'), `${f}: ${ref} debe ser absoluta`).toBe(true);
        expect(exists(p), `${f}: ${ref}`).toBe(true);
        if (frag) {
          const target = site.get(p.endsWith('/') ? p.slice(1) + 'index.html' : p.slice(1)) ?? '';
          expect(ids(target).has(frag), `${f}: ${ref}`).toBe(true);
        }
      }
    }
    // Cada página enlaza a todas las páginas de su idioma (pie).
    for (const page of PAGES) for (const lang of LANGS) for (const p of PAGES) expect(html(page, lang)).toContain(`href="${p.path[lang]}"`);
  });

  it('sin recursos externos, sin scripts ni estilos en línea y sin rastreadores', () => {
    const externalLinks = new Set<string>();
    for (const f of HTML_FILES) {
      const doc = site.get(f) ?? '';
      // Scripts propios, el logo de la marca (SVG del mismo origen, identidad v2) y las imágenes propias de la portada
      // (el tablero real de la portada y las capturas del juego, del mismo origen); nada más.
      for (const s of attrs(doc, 'src')) {
        expect(s, f).toMatch(/^\/assets\/([a-z-]+\.js|brand\/[a-z0-9-]+\.svg|img\/tablero\.webp|img\/(es-419|en|pt-BR)\/\d{2}\.webp)$/);
      }
      for (const s of attrs(doc, 'srcset')) expect(s, f).toMatch(/^\/assets\/brand\/[a-z0-9-]+\.svg$/);
      for (const m of doc.matchAll(/<(img|source)\b[^>]*>/g)) {
        expect(m[0], f).toMatch(/(src|srcset)="\/assets\/(brand\/[a-z0-9-]+\.svg|img\/[a-zA-Z0-9/.-]+)"/);
      }
      for (const m of doc.matchAll(/<link\b[^>]*>/g)) {
        const href = /href="([^"]*)"/.exec(m[0])?.[1] ?? '';
        expect(href.startsWith('/') && !href.startsWith('//'), `${f}: ${m[0]}`).toBe(true);
      }
      expect(doc, f).not.toMatch(/<script(?![^>]*\bsrc=)[^>]*>/); // ningún script en línea
      expect(doc, f).not.toMatch(/<(style|iframe|object|embed|video|audio|base)\b/);
      expect(doc, f).not.toMatch(/\sstyle="|\son[a-z]+="|javascript:/i);
      expect(doc, f).not.toMatch(/googletagmanager|google-analytics|gtag\(|facebook\.net|fonts\.googleapis|cdn\./i);
      for (const m of doc.matchAll(/<a\b[^>]*href="(https?:[^"]*)"[^>]*>/g)) {
        externalLinks.add(m[1]);
        expect(m[0], f).toMatch(/rel="noopener"/);
      }
    }
    // Las únicas salidas son enlaces (no recursos) al sitio del desarrollador y a las políticas de Google como socio de
    // anuncios (AdMob, D-049, y Unity Ads en su mediación, añadido de D-049 del 2026-10-27), las de los proveedores
    // (Firebase y AWS) y los textos de las licencias de terceros de Créditos (T-L13, D-057).
    expect([...externalLinks].sort()).toEqual([
      'https://aws.amazon.com/privacy/',
      'https://developer.android.com/studio/terms',
      'https://firebase.google.com/support/privacy',
      'https://openfontlicense.org',
      'https://opensource.org/license/bsd-3-clause',
      'https://opensource.org/license/mit',
      'https://parallext.com',
      'https://play.google.com/store/apps/details?id=com.parallext.tintalu&amp;hl=en&amp;referrer=utm_source%3Dtintalu.com%26utm_medium%3Dweb',
      'https://play.google.com/store/apps/details?id=com.parallext.tintalu&amp;hl=es_419&amp;referrer=utm_source%3Dtintalu.com%26utm_medium%3Dweb',
      'https://play.google.com/store/apps/details?id=com.parallext.tintalu&amp;hl=pt_BR&amp;referrer=utm_source%3Dtintalu.com%26utm_medium%3Dweb',
      'https://policies.google.com/privacy',
      'https://policies.google.com/technologies/partner-sites',
      'https://unity.com/legal',
      'https://unity.com/legal/game-player-and-app-user-privacy-policy',
      'https://unity3d.com/legal/licenses/unity_companion_license',
      'https://www.apache.org/licenses/LICENSE-2.0',
    ]);
    const css = site.get('assets/site.css') ?? '';
    expect(css).not.toMatch(/@import|url\(|@font-face/);
    const js = site.get('assets/delete-account.js') ?? '';
    expect(js).not.toMatch(/https?:\/\/|document\.cookie|localStorage|sessionStorage|eval\(|new Function/);
    // Ningún carácter fuera de ASCII en el script (se sirve sin charset).
    expect([...js].every((c) => c.charCodeAt(0) < 128)).toBe(true);
  });

  it('la tabla de datos de la privacidad tiene una sola fila de anuncios (AD_ID) y una de Crashlytics por idioma', () => {
    // Guarda de la fusión 5699efd5, que repitió la fila de anuncios y perdió la de Crashlytics.
    const privacy = PAGES.find((p) => p.id === 'privacy');
    if (!privacy) throw new Error('Falta la página de privacidad');
    for (const lang of LANGS) {
      const doc = html(privacy, lang);
      const start = doc.indexOf('<h2 id="datos"');
      const table = doc.slice(start, doc.indexOf('</table>', start));
      const rows = [...table.matchAll(/<tr><td>[\s\S]*?<\/tr>/g)].map((m) => m[0]);
      expect(rows.filter((r) => r.includes('AD_ID')), lang).toHaveLength(1);
      expect(rows.filter((r) => r.includes('Firebase Crashlytics')), lang).toHaveLength(1);
    }
  });

  it('la página de borrado tiene el formulario completo en cada idioma', () => {
    const page = PAGES.find((p) => p.id === 'delete');
    if (!page) throw new Error('sin página de borrado');
    expect(page.script).toBe('/assets/delete-account.js');
    for (const lang of LANGS) {
      const doc = html(page, lang);
      for (const id of ['delete-form', 'account-code', 'delete-submit', 'delete-step-code', 'delete-step-confirm', 'delete-confirm-code', 'delete-yes', 'delete-no', 'delete-status']) {
        expect(ids(doc).has(id), `${lang}: #${id}`).toBe(true);
      }
      for (const key of Object.keys(UI[lang].deleteForm.msg)) {
        const attr = 'data-msg-' + key.replace(/[A-Z]/g, (c) => '-' + c.toLowerCase());
        expect(doc, `${lang}: ${attr}`).toMatch(new RegExp(`${attr}="[^"]+"`));
      }
      expect(doc, lang).toContain('{minutes}');
      expect(doc, lang).toMatch(/<form id="delete-form"[^>]*\smethod="post"/); // sin JS nunca un GET con el código en la URL
      expect(doc, lang).toMatch(/<label for="account-code">/);
      expect(doc, lang).toMatch(/role="status" aria-live="polite"/);
      expect(doc, lang).toContain('<noscript>');
    }
  });

  it('la página de borrado trae el aviso de «disponible pronto» oculto, con la vía del juego y el correo de privacidad', () => {
    const page = PAGES.find((p) => p.id === 'delete');
    if (!page) throw new Error('sin página de borrado');
    for (const lang of LANGS) {
      const doc = html(page, lang);
      const soon = /<div id="delete-soon" class="notice" hidden>\s*<p>([\s\S]*?)<\/p>\s*<\/div>/.exec(doc)?.[1];
      expect(soon, lang).toBeDefined();
      expect(soon, lang).toContain('privacy@tintalu.com'); // D-041, añadido del 2026-10-25
      expect(decode(soon ?? ''), lang).toContain(lang === 'es-419' ? 'Eliminar cuenta y datos' : lang === 'en' ? 'Delete account and data' : 'Excluir conta e dados');
      // El aviso va antes del formulario y los dos empiezan ocultos: el script enseña uno u otro.
      expect(doc.indexOf('id="delete-soon"'), lang).toBeLessThan(doc.indexOf('id="delete-form"'));
      expect(doc, lang).toMatch(/<form id="delete-form"[^>]*\shidden/);
    }
    expect(new Set(LANGS.map((l) => UI[l].deleteForm.soon)).size).toBe(LANGS.length);
    const js = site.get('assets/delete-account.js') ?? '';
    expect(js).toContain('delete-soon');
    expect(js).toContain('deleteEnabled');
  });

  it('sin dominio: canonical y hreflang relativos (con x-default) y robots.txt sin indexar', () => {
    for (const page of PAGES) {
      for (const lang of LANGS) {
        const doc = html(page, lang);
        expect(doc).toContain(`<link rel="canonical" href="${page.path[lang]}">`);
        expect(doc).toContain(`<link rel="alternate" hreflang="x-default" href="${page.path['es-419']}">`);
        expect(doc.match(/rel="canonical"/g)).toHaveLength(1);
      }
    }
    expect(site.get('robots.txt')).toBe('User-agent: *\nDisallow: /\n');
    expect(robotsTxt()).toBe('User-agent: *\nDisallow: /\n');
  });

  it('con dominio: canonical y hreflang absolutos; robots.txt deja indexar solo si es indexable (prod)', () => {
    const origin = 'https://example.com';
    const prod = renderSite({ origin, indexable: true });
    const devWithDomain = renderSite({ origin });
    expect(prod.get('robots.txt')).toBe('User-agent: *\nAllow: /\n');
    expect(devWithDomain.get('robots.txt')).toBe('User-agent: *\nDisallow: /\n');
    for (const page of PAGES) {
      for (const lang of LANGS) {
        const doc = prod.get(fileForPath(page.path[lang])) ?? '';
        expect(doc).toContain(`<link rel="canonical" href="${origin}${page.path[lang]}">`);
        for (const l of LANGS) expect(doc).toContain(`<link rel="alternate" hreflang="${l}" href="${origin}${page.path[l]}">`);
        expect(doc).toContain(`<link rel="alternate" hreflang="x-default" href="${origin}${page.path['es-419']}">`);
        // Los enlaces de navegación siguen siendo relativos (funcionan igual en www. y en *.cloudfront.net).
        expect(doc).toContain(`<a href="${page.path[lang]}"`);
      }
    }
  });

  it('las variantes con dominio son el mismo sitio: solo cambian las URL de canonical y hreflang y robots.txt', () => {
    const origin = 'https://example.com';
    const prod = renderSite({ origin, indexable: true });
    expect([...prod.keys()].sort()).toEqual([...site.keys()].sort());
    for (const [f, content] of site) {
      if (f === 'robots.txt') continue;
      const relative = (prod.get(f) ?? '').replace(/(<link rel="(?:canonical|alternate)"[^>]*href=")https:\/\/example\.com/g, '$1');
      expect(relative, f).toBe(content);
    }
  });

  it('rechaza un origen no válido y que se indexe sin dominio', () => {
    for (const bad of ['http://example.com', 'https://example.com/', 'example.com', 'https://ex ample.com']) {
      expect(() => renderSite({ origin: bad }), bad).toThrow(/Origen/);
    }
    expect(() => renderSite({ indexable: true })).toThrow(/indexable/);
  });

  it('app-ads.txt: solo las líneas activas, AdMob (D-049; solo la cuenta de Parallext, LLC desde que se canceló la anterior, D-073) Unity Ads (añadido de D-049 del 2026-10-27) y sus vendedores, sin comentarios (D-064)', () => {
    const ads = site.get('app-ads.txt') ?? '';
    const lines = ads.split('\n').filter((l) => l.trim() !== '');
    // La cuenta anterior de AdMob se canceló el 2026-12-09: su línea ya no autoriza a nadie y no debe volver.
    expect(lines.slice(0, 2)).toEqual([
      'google.com, pub-6913347222770739, DIRECT, f08c47fec0942fa0',
      'unity.com, 20067668703382, DIRECT',
    ]);
    expect(ads).not.toContain('pub-2916158449453694');
    // Los vendedores autorizados que recomienda Unity Ads para la organización 20067668703382 (164 líneas, 2026-12-02),
    // tal como los da su panel: formato IAB, sin repetidas.
    expect(lines).toHaveLength(2 + 164);
    expect(lines).toContain('unity.com, 157808004, DIRECT, 96cabb5fbdde37a7');
    for (const l of lines) expect(l, l).toMatch(/^[a-z0-9.-]+, [A-Za-z0-9_-]+, (DIRECT|RESELLER)(, [a-z0-9]+)?$/);
    expect(new Set(lines).size).toBe(lines.length);
    expect(ads).not.toMatch(/#|\[\[/);
    expect(ads).not.toMatch(/applovin/i);
  });
});
