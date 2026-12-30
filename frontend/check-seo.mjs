import assert from 'node:assert/strict';
import { chromium } from 'playwright';
import { preview } from 'vite';

const server = await preview({ preview: { host: '127.0.0.1', port: 0 } });
const origin = server.resolvedUrls.local[0];
try {
  const browser = await chromium.launch();
  try {
    const staticPage = await browser.newPage({ javaScriptEnabled: false });
    await staticPage.goto(origin);
    assert.equal(await staticPage.locator('h1').count(), 1);
    assert.equal(await staticPage.locator('details').count(), 4);
    const canonical = staticPage.locator('link[rel="canonical"]');
    if (await canonical.count()) {
      const home = await canonical.getAttribute('href');
      assert.ok((await (await fetch(origin + 'sitemap.xml')).text()).includes(`<loc>${home}</loc>`));
      assert.ok((await (await fetch(origin + 'robots.txt')).text()).includes(home + 'sitemap.xml'));
    }
    const page = await browser.newPage();
    page.setDefaultTimeout(5000);
    await page.goto(origin);
    await page.locator('header a[href="/giris"]').click();
    await page.waitForSelector('meta[name="robots"][content="noindex"]', { state: 'attached' });
    assert.equal(await page.locator('link[rel="canonical"]').count(), 0);
    await page.goBack();
    await page.waitForSelector('meta[name="description"]', { state: 'attached' });
    assert.equal(await page.title(), await staticPage.title());
    assert.equal(await page.locator('link[rel="canonical"]').count(), await canonical.count());
    console.log('SEO checks passed');
  } finally {
    await browser.close();
  }
} finally {
  await server.close();
}
