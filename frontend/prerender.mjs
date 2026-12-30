import { readFile, writeFile } from 'node:fs/promises';
import { createServer, loadEnv } from 'vite';
import { createElement } from 'react';
import { renderToStaticMarkup } from 'react-dom/server';
import { MemoryRouter } from 'react-router-dom';

const site = loadEnv('production', process.cwd()).VITE_SITE_URL?.trim();
let metadata = '';
let robots = 'User-agent: *\nAllow: /\n';
if (site) {
  const url = new URL(site);
  if (!/^https?:$/.test(url.protocol) || url.href !== url.origin + '/') {
    throw new Error('VITE_SITE_URL yalnızca protokol ve alan adı içermeli.');
  }
  const home = url.href;
  metadata = `<link rel="canonical" href="${home}"/>
  <meta property="og:url" content="${home}"/>
  <meta property="og:image" content="${home}saha.jpg"/>
  <script type="application/ld+json">${JSON.stringify({
    '@context': 'https://schema.org', '@type': 'WebSite',
    name: 'KadroGol', url: home, inLanguage: 'tr-TR',
  })}</script>`;
  robots += `Sitemap: ${home}sitemap.xml\n`;
  await writeFile('dist/sitemap.xml', `<?xml version="1.0" encoding="UTF-8"?>
<urlset xmlns="http://www.sitemaps.org/schemas/sitemap/0.9"><url><loc>${home}</loc></url></urlset>`);
} else {
  console.warn('VITE_SITE_URL eksik. Canonical, site haritası ve alan adına bağlı etiketler oluşturulmadı.');
}
await writeFile('dist/robots.txt', robots);

const server = await createServer({ server: { middlewareMode: true, hmr: false, watch: null } });
try {
  const { Landing } = await server.ssrLoadModule('/src/ui/Public.tsx');
  const markup = renderToStaticMarkup(createElement(MemoryRouter, null, createElement(Landing, { home: null })));
  const html = await readFile('dist/index.html', 'utf8');
  if (!html.includes('<!-- site-metadata -->') || !html.includes('<div id="root"></div>')) {
    throw new Error('index.html içinde ön işleme alanları bulunamadı.');
  }
  await writeFile('dist/index.html', html.replace('<!-- site-metadata -->', metadata)
    .replace('<div id="root"></div>', () => `<div id="root">${markup}</div>`));
} finally {
  await server.close();
}
