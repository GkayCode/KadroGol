import { expect, test, type Page } from '@playwright/test';

test.beforeEach(async ({ page }) => {
  const apiOrigin = process.env.E2E_API_ORIGIN;
  if (apiOrigin) await page.route('http://localhost:5000/api/**', route => {
    const url = new URL(route.request().url());
    return route.continue({ url: new URL(url.pathname + url.search, apiOrigin).href });
  });
});

test('oturum açmamış kullanıcı korumalı oyuncu sayfasından girişe yönlendirilir', async ({ page }) => {
  await page.goto('/community');

  await expect(page).toHaveURL(/\/giris$/);
  await expect(page.getByRole('heading', { name: 'Giriş Yap' })).toBeVisible();
});

test('mobil giriş ekranı görünür ve yatay taşma oluşturmaz', async ({ page }) => {
  await page.setViewportSize({ width: 390, height: 844 });
  await page.goto('/giris');

  await expect(page.getByRole('heading', { name: 'Giriş Yap' })).toBeVisible();
  await expect(page.getByRole('button', { name: 'Giriş Yap' })).toBeVisible();
  const hasHorizontalOverflow = await page.evaluate(() => document.documentElement.scrollWidth > document.documentElement.clientWidth);
  expect(hasHorizontalOverflow).toBe(false);
});

const playerEmail = process.env.E2E_PLAYER_EMAIL;
const playerPassword = process.env.E2E_PLAYER_PASSWORD;
const managerEmail = process.env.E2E_MANAGER_EMAIL;
const managerPassword = process.env.E2E_MANAGER_PASSWORD;
const adminEmail = process.env.E2E_ADMIN_EMAIL;
const adminPassword = process.env.E2E_ADMIN_PASSWORD;

async function signIn(page: import('@playwright/test').Page, email: string, password: string) {
  await page.goto('/giris');
  await page.getByLabel('E-posta').fill(email);
  await page.getByLabel('Şifre', { exact: true }).fill(password);
  if (email === managerEmail) await page.getByLabel('Beni hatırla').check();
  await page.getByRole('button', { name: 'Giriş Yap' }).click();
  await expect(page).not.toHaveURL('/giris');
  expect(await page.evaluate(() => Boolean(localStorage.getItem('kadrogol.token')))).toBe(email === managerEmail);
}

test('oyuncu giriş yapar, topluluk akışını açar ve yönetici sayfasına erişemez', async ({ page }) => {
  test.skip(!playerEmail || !playerPassword, 'E2E_PLAYER_EMAIL ve E2E_PLAYER_PASSWORD verilmelidir.');

  await signIn(page, playerEmail!, playerPassword!);
  await expect(page.getByRole('heading', { name: /takımını tamamla/i })).toBeVisible();

  const provinceResponsePromise = page.waitForResponse(response => response.url().endsWith('/api/locations/provinces'));
  await page.getByRole('link', { name: /Topluluğa katıl/i }).click();
  await expect(page).toHaveURL(/\/community$/);
  await expect(page.getByRole('heading', { name: 'Topluluk' })).toBeVisible();
  await expect(page.getByRole('alert')).toHaveCount(0);
  const provinceResponse = await provinceResponsePromise;
  expect(provinceResponse.ok()).toBe(true);
  expect(await provinceResponse.json()).toHaveLength(81);

  await page.goto('/');
  await expect(page.getByRole('link', {name: 'Uygulamaya Git'})).toHaveAttribute('href', '/app');
  await page.goto('/kayit');
  await expect(page).toHaveURL('/app');
  await page.goto('/admin');
  await expect(page).toHaveURL('/app');
  await expect(page.getByRole('link', { name: 'Kullanıcılar' })).toHaveCount(0);
});

test('saha yöneticisi kendi paneline gider ve oyuncu menüsü görmez', async ({ page }) => {
  test.skip(!managerEmail || !managerPassword, 'E2E_MANAGER_EMAIL ve E2E_MANAGER_PASSWORD verilmelidir.');

  await signIn(page, managerEmail!, managerPassword!);
  await expect(page).toHaveURL('/isletme');
  await expect(page.getByRole('heading', { name: 'Saha yönetimi' })).toBeVisible();
  await expect(page.getByRole('link', { name: 'Rezervasyonlar' })).toBeVisible();
  await page.goto('/community');
  await expect(page).toHaveURL('/isletme');
  await expect(page.getByRole('link', { name: 'Topluluk' })).toHaveCount(0);
});

test('admin yönetim panelini görür ve saha onaylarına erişebilir', async ({ page }) => {
  test.skip(!adminEmail || !adminPassword, 'E2E_ADMIN_EMAIL ve E2E_ADMIN_PASSWORD verilmelidir.');

  await signIn(page, adminEmail!, adminPassword!);
  await expect(page).toHaveURL('/admin');
  await expect(page.getByRole('heading', { name: 'Yönetim özeti' })).toBeVisible();
  await expect(page.getByRole('link', { name: 'Saha onayları' })).toBeVisible();
  await page.getByRole('link', { name: 'Saha onayları' }).click();
  await expect(page.getByRole('heading', { name: 'Saha onayları' })).toBeVisible();
  await expect(page.getByRole('link', { name: 'Topluluk' })).toHaveCount(0);
});

test('tanıtım ve üyelik ekranları farklı genişliklere sığar', async ({ page }) => {
  for (const path of ['/', '/kayit', '/giris']) {
    await page.goto(path);
    await expect(page.locator('h1')).toBeVisible();
    for (const width of [320, 390, 768, 1440]) {
      await page.setViewportSize({width, height: 900});
      expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBe(width);
    }
  }
});

async function confirmEmail(page: Page, email: string) {
  const code = page.getByLabel('Doğrulama kodu');
  await expect(code).toBeVisible();
  await expect(page.getByRole('button', { name: /Tekrar gönder/ })).toBeDisabled();
  const response = await page.request.get('http://127.0.0.1:5189/test/mail', { params: { email } });
  expect(response.ok()).toBeTruthy();
  await code.fill(await response.text());
  await page.getByRole('button', { name: 'Doğrula ve kaydol' }).click();
}

test('oyuncu kaydı şifreleri doğrular ve girişe döner', async ({ page }) => {
  test.skip(process.env.KG_ISOLATED_TEST_HOST !== '1' || !process.env.E2E_REGISTER_EMAIL, 'Yeni kayıt için test adresi gerekli.');
  await page.goto('/kayit');
  await page.locator('[name=firstName]').fill('Deniz');
  await page.locator('[name=lastName]').fill('Kaya');
  await page.getByLabel('E-posta').fill(process.env.E2E_REGISTER_EMAIL!);
  await page.locator('#password').fill('TestOnly_12345');
  await page.locator('#confirm').fill('TestOnly_12346');
  const submit = page.getByRole('button', {name:'Kayıt Ol'});
  await submit.click();
  await expect(page.getByRole('alert')).toContainText('eşleşmiyor');
  await page.locator('#confirm').fill('TestOnly_12345');
  await submit.click();
  await confirmEmail(page, process.env.E2E_REGISTER_EMAIL!);
  await expect(page).toHaveURL('/giris');
  await expect(page.getByRole('status')).toContainText('Kayıt başarılı');
});

test('işletme hesabıyla kayıt olup panele girer', async ({ page }) => {
  const email = process.env.E2E_REGISTER_MANAGER_EMAIL;
  test.skip(process.env.KG_ISOLATED_TEST_HOST !== '1' || !email, 'Yeni işletme kaydı için test adresi gerekli.');
  await page.goto('/kayit');
  await page.getByRole('button', {name:'Halı saha işletmesi'}).click();
  await expect(page.locator('[name=city]')).toHaveCount(0);
  await page.locator('[name=firstName]').fill('Ece');
  await page.locator('[name=lastName]').fill('Ak');
  await page.getByLabel('E-posta').fill(email!);
  await page.locator('#password').fill('TestOnly_12345');
  await page.locator('#confirm').fill('TestOnly_12345');
  await page.getByRole('button', {name:'Kayıt Ol'}).click();
  await confirmEmail(page, email!);
  await expect(page).toHaveURL('/giris');
  await signIn(page, email!, 'TestOnly_12345');
  await expect(page).toHaveURL('/isletme');
});

test('admin kendi şifresini değiştirir ve yeni şifreyle giriş yapar', async ({ page }) => {
  test.skip(process.env.KG_ISOLATED_TEST_HOST !== '1' || process.env.E2E_API_ORIGIN !== undefined ||
    process.env.VITE_API_URL !== 'http://127.0.0.1:5189/api', 'Yalnızca geçici test hesabında çalışır.');
  const next = 'YeniTest_' + Date.now();
  await signIn(page, adminEmail!, adminPassword!);
  await page.getByRole('link', { name: 'Şifremi değiştir' }).click();
  const current = page.getByLabel('Mevcut şifre', { exact: true });
  await current.fill('YanlisTest_123');
  await page.getByLabel('Yeni şifre', { exact: true }).fill(next);
  const confirm = page.getByLabel('Yeni şifre tekrarı', { exact: true });
  await confirm.fill(next + 'x');
  const save = page.getByRole('button', { name: 'Şifreyi değiştir' });
  await save.click();
  await expect(page.getByRole('alert')).toContainText('eşleşmiyor');
  await confirm.fill(next);
  await save.click();
  await expect(page.getByRole('alert')).toContainText('Mevcut şifre hatalı');
  await current.fill(adminPassword!);
  await save.click();
  await expect(page).toHaveURL('/giris');
  await expect(page.getByRole('status')).toContainText('Şifren değiştirildi');
  await signIn(page, adminEmail!, next);
  await expect(page).toHaveURL('/admin');
});
