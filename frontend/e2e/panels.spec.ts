import { expect, test, type Page } from '@playwright/test';

async function session(page: Page, role: string, responses: Record<string, unknown>) {
  await page.addInitScript(() => {
    sessionStorage.setItem('kadrogol.token', 'panel-test');
    sessionStorage.setItem('kadrogol.expiresAt', new Date(Date.now() + 3600000).toISOString());
  });
  await page.route('**/api/**', (route) => {
    const path = new URL(route.request().url()).pathname.slice(5);
    return route.fulfill({
      json:
        path === 'me'
          ? { id: 1, role, firstName: 'Ece', lastName: 'Test', profile: { city: 'Adana' } }
          : (responses[path] ?? []),
    });
  });
}

test('Maç bul açılışta API ücretini gösterir ve başvuruyu iletir', async ({ page }) => {
  await session(page, 'Player', {
    matches: [
      {
        id: 9,
        pitch: null,
        city: 'Adana',
        district: 'Seyhan',
        requestedPosition: 'Defans, Orta saha',
        matchDateTime: '2030-05-02T18:00:00Z',
        durationMinutes: 60,
        perPlayerFee: 45,
        currentPlayers: 8,
        maxPlayers: 10,
      },
    ],
  });
  await page.goto('/matches');
  await page.getByText('45.00 ₺').click();
  await expect(page.getByText('Katılım Ücreti 45.00 ₺')).toBeVisible();
  await page.getByLabel('Başvurduğun mevki').fill('Orta saha');
  await page.getByLabel('Mesaj').fill('Gelebilirim');
  const request = page.waitForRequest((r) => r.url().endsWith('/matches/9/requests') && r.method() === 'POST');
  await page.getByRole('button', { name: 'Katılma İsteği Gönder' }).click();
  expect((await request).postDataJSON()).toEqual({ requestedPosition: 'Orta saha', message: 'Gelebilirim' });
});

test('Rezervasyon detayında kurucu iletişim bilgisi görünür', async ({ page }) => {
  const start = new Date();
  start.setHours(18, 0, 0, 0);
  await session(page, 'Manager', {
    'manager/pitches': [{ id: 1, name: 'Park' }],
    'manager/pitches/1/matches': [
      {
        id: 5,
        title: 'Ece maçı',
        start: start.toISOString(),
        end: new Date(start.getTime() + 3600000).toISOString(),
        matchDateTime: start.toISOString(),
        creatorEmail: 'ece@example.test',
        creator: 'Ece',
        pitch: 'Park',
        totalPrice: 900,
        durationMinutes: 60,
        currentPlayers: 9,
        maxPlayers: 10,
      },
    ],
  });
  await page.goto('/bookings');
  await page.getByText('Ece maçı').click();
  await expect(page.getByText('ece@example.test')).toBeVisible();
});

test('Admin rol ve hesap işlemlerini aynı tabloda görür', async ({ page }) => {
  await session(page, 'Admin', {
    'admin/users': [
      { id: 2, firstName: 'Ali', lastName: 'Test', role: 'Player', email: 'ali@example.test', isActive: true },
    ],
  });
  await page.goto('/admin/users');
  const row = page.getByRole('row').filter({ hasText: 'ali@example.test' });
  await expect(row.locator('.p-dropdown-label').filter({ hasText: 'Oyuncu' })).toBeVisible();
  await expect(row.getByRole('button', { name: 'Devre dışı bırak' })).toBeVisible();
});

test('Panel yaklaşan maçla tamamlanmış maç skorunu ayırır', async ({ page }) => {
  await session(page, 'Player', {
    'me/upcoming': [{ matchId: 2, pitch: 'Park', matchDateTime: new Date(Date.now() + 3600000).toISOString() }],
    'me/history': {
      matches: [
        { matchId: 1, matchDateTime: '2025-01-01', pitch: 'Kent', homeScore: 3, awayScore: 1, status: 'Completed' },
      ],
      teammates: [],
    },
  });
  await page.goto('/app');
  await expect(page.getByText(/sn kaldı/)).toBeVisible();
  await expect(page.getByText('Tamamlandı · 3 – 1')).toBeVisible();
});

test('Sakai mobil menüsü açılır, sayfa değişiminde kapanır ve taşmaz', async ({ page }) => {
  await page.setViewportSize({ width: 390, height: 844 });
  await session(page, 'Admin', { 'admin/stats': { players: 7, pitches: 5, weeklyMatches: 4 } });
  await page.goto('/admin');
  const toggle = page.getByRole('button', { name: 'Ana menüyü aç veya kapat' });
  await expect(toggle).toHaveAttribute('aria-expanded', 'false');
  await toggle.click();
  await page.getByRole('link', { name: 'Kullanıcılar' }).click();
  await expect(page).toHaveURL('/admin/users');
  await expect(toggle).toHaveAttribute('aria-expanded', 'false');
  await expect.poll(() => page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true);
});

test('Sakai masaüstü menüsü ve yazı boyutu tercihi korunur', async ({ page }) => {
  await session(page, 'Admin', { 'admin/stats': { players: 7 } });
  await page.goto('/admin');
  const toggle = page.getByRole('button', { name: 'Ana menüyü aç veya kapat' });
  await toggle.click();
  await expect(toggle).toHaveAttribute('aria-expanded', 'false');
  await page.getByRole('button', { name: 'Panel ayarları' }).click();
  await page.getByRole('button', { name: 'Büyüt' }).click();
  await page.reload();
  await expect(toggle).toHaveAttribute('aria-expanded', 'false');
  await expect(page.locator('html')).toHaveCSS('font-size', '16px');
});

test('Saha yöneticisi tesis fotoğrafını büyütebilir', async ({ page }) => {
  await session(page, 'Manager', {
    'manager/pitches': [{ id: 2, name: 'Çınar Arena', imageUrl: '/logo.png', isActive: true, pricePerHour: 1500 }],
  });
  await page.goto('/isletme');
  const thumbnail = page.locator('.pitch-thumb');
  await expect(thumbnail.getByRole('img', { name: 'Çınar Arena' })).toBeVisible();
  await thumbnail.getByRole('button').click();
  await expect(page.locator('.p-image-preview')).toBeVisible();
});

test('Oyuncunun profil fotoğrafı topluluk ilanında görünür', async ({ page }) => {
  await session(page, 'Player', {
    'social/feed': [{
      id: 7, owner: 'Deniz Aras', avatarUrl: '/logo.png', sharedMatches: 2, perPlayerFee: 100,
      matchDateTime: '2030-06-12T18:00:00Z', city: 'Kocaeli', district: 'İzmit', missingPlayers: 2,
    }],
  });
  await page.goto('/community');
  const image = page.locator('.social-author img');
  await image.scrollIntoViewIfNeeded();
  await expect(image).toHaveAttribute('src', '/logo.png');
  await expect.poll(() => image.evaluate((el: HTMLImageElement) => el.naturalWidth)).toBeGreaterThan(0);
});
