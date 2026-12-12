import { chromium } from 'playwright';
import { writeFile } from 'node:fs/promises';

const APP = 'http://localhost:5173';
const API = 'http://localhost:5080';
const out = 'D:/Projects/DEPI-Round5-Project/TechWise Web Application/docs/agent-progress/demo-sprint';
const PASSWORD = 'Phase10-E2E-pass!';

const unique = (prefix) => `g.nav.${prefix}.${Date.now()}@techwise.test`;

const register = async (email) => {
  const response = await fetch(`${API}/api/v1/auth/register`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ email, displayName: 'Navigation Person', password: PASSWORD }),
  });
  if (!response.ok) throw new Error(`register ${response.status}: ${await response.text()}`);
  return response.json();
};

const browser = await chromium.launch({ headless: true });
const errors = [];
const attach = (page) => {
  page.on('pageerror', (error) => errors.push('pageerror: ' + error.message));
  page.on('console', (message) => {
    if (message.type() === 'error') errors.push('console: ' + message.text());
  });
};
const shoot = (page, name) => page.screenshot({ path: `${out}/${name}.png`, fullPage: true });
const resolvedTheme = (page) => page.evaluate(() => document.documentElement.dataset.theme);

const result = { generatedAt: new Date().toISOString(), navigation: {}, consoleErrors: errors };

const catalogue = await (
  await fetch(`${API}/api/v1/catalog/products?category=laptops&pageSize=5&currency=GBP`)
).json();
const laptop = catalogue.items.map((item) => item.product)[0];

// ---------------- Journey 8a: ordinary user is denied the admin route ----------------
{
  const email = unique('user');
  const session = await register(email);
  const context = await browser.newContext({ viewport: { width: 1440, height: 1000 } });
  await context.addInitScript(
    ([key, value]) => window.sessionStorage.setItem(key, value),
    ['techwise.session', JSON.stringify(session)],
  );
  const page = await context.newPage();
  attach(page);

  await page.goto(`${APP}/admin`, { waitUntil: 'networkidle' });
  const deniedHeading = page.getByRole('heading', { name: 'Administrator access required' });
  const deniedVisible = await deniedHeading.isVisible().catch(() => false);

  const apiDenial = await fetch(`${API}/api/v1/admin/users/${session.user.userId}/roles`, {
    method: 'POST',
    headers: {
      Authorization: `Bearer ${session.accessToken}`,
      'Content-Type': 'application/json',
    },
    body: JSON.stringify({ roleCode: 'Administrator' }),
  });

  await shoot(page, 'package-g-admin-denied-1440');
  result.navigation.adminDenied = {
    email,
    pageShowsDenied: deniedVisible,
    apiStatus: apiDenial.status,
  };
  await page.close();
  await context.close();
}

// ---------------- Journey 8b: desktop keyboard theme menu + breadcrumbs ----------------
{
  const context = await browser.newContext({ viewport: { width: 1440, height: 1000 } });
  const page = await context.newPage();
  attach(page);
  await page.goto(`${APP}/product/${laptop.productId}`, { waitUntil: 'networkidle' });

  const breadcrumb = page.getByRole('navigation', { name: 'Breadcrumb' });
  const breadcrumbVisible = await breadcrumb.isVisible().catch(() => false);
  const currentCrumb = await breadcrumb.locator('[aria-current="page"]').innerText().catch(() => '');
  const primaryNavVisible = await page
    .getByRole('navigation', { name: 'Primary' })
    .first()
    .isVisible()
    .catch(() => false);

  const themeTrigger = page.getByRole('button', { name: /^Theme:/ }).first();
  await themeTrigger.focus();
  await page.keyboard.press('ArrowDown');
  const menu = page.getByRole('menu', { name: 'Colour theme' });
  await menu.waitFor({ timeout: 10_000 });
  await page.waitForTimeout(150);
  await page.keyboard.press('End');
  await page.keyboard.press('Enter');
  await page.waitForTimeout(400);
  const darkTheme = await resolvedTheme(page);
  await shoot(page, 'package-g-nav-desktop-dark-1440');

  // Escape closes without changing the selection.
  await themeTrigger.focus();
  await page.keyboard.press('ArrowDown');
  await menu.waitFor({ timeout: 10_000 });
  await page.keyboard.press('Escape');
  const escapeClosed = await menu.isHidden().catch(() => false);
  const focusReturned = await page.evaluate(() => {
    const active = document.activeElement;
    return active instanceof HTMLElement ? active.getAttribute('aria-label') ?? '' : '';
  });

  // Choose Light explicitly with the keyboard.
  await themeTrigger.focus();
  await page.keyboard.press('ArrowDown');
  await menu.waitFor({ timeout: 10_000 });
  await page.waitForTimeout(150);
  await page.keyboard.press('Home');
  await page.keyboard.press('ArrowDown');
  await page.keyboard.press('Enter');
  await page.waitForTimeout(400);
  const lightTheme = await resolvedTheme(page);
  await shoot(page, 'package-g-nav-desktop-light-1440');

  result.navigation.desktopKeyboard = {
    breadcrumbVisible,
    currentCrumb,
    primaryNavVisible,
    darkTheme,
    lightTheme,
    escapeClosed,
    focusReturnedToTrigger: /^Theme:/.test(focusReturned),
  };
  await page.close();
  await context.close();
}

// ---------------- Journey 8c: mobile light/dark, drawer, no overflow ----------------
{
  const context = await browser.newContext({ viewport: { width: 390, height: 844 } });
  await context.addInitScript(() => window.localStorage.setItem('techwise.theme', 'light'));
  const page = await context.newPage();
  attach(page);
  await page.goto(`${APP}/home`, { waitUntil: 'networkidle' });
  await page.waitForTimeout(400);

  const lightTheme = await resolvedTheme(page);
  const overflowLight = await page.evaluate(
    () => document.documentElement.scrollWidth - window.innerWidth,
  );
  await shoot(page, 'package-g-nav-mobile-light-390');

  // Keyboard-open the navigation drawer, confirm it is a real dialog, then close with Escape.
  await page.getByRole('button', { name: 'Open navigation menu' }).focus();
  await page.keyboard.press('Enter');
  const drawer = page.getByRole('dialog');
  await drawer.waitFor({ timeout: 10_000 });
  const drawerHasShop = await drawer.getByRole('link', { name: 'Shop' }).isVisible().catch(() => false);
  await page.keyboard.press('Escape');
  const drawerClosed = await drawer.isHidden().catch(() => false);

  // Keyboard switch to dark on mobile.
  const themeTrigger = page.getByRole('button', { name: /^Theme:/ }).first();
  await themeTrigger.focus();
  await page.keyboard.press('ArrowDown');
  const menu = page.getByRole('menu', { name: 'Colour theme' });
  await menu.waitFor({ timeout: 10_000 });
  await page.waitForTimeout(150);
  await page.keyboard.press('End');
  await page.keyboard.press('Enter');
  await page.waitForTimeout(400);
  const darkTheme = await resolvedTheme(page);
  const overflowDark = await page.evaluate(
    () => document.documentElement.scrollWidth - window.innerWidth,
  );
  await shoot(page, 'package-g-nav-mobile-dark-390');

  result.navigation.mobile = {
    lightTheme,
    darkTheme,
    overflowLightPx: overflowLight,
    overflowDarkPx: overflowDark,
    drawerHasShop,
    drawerClosedOnEscape: drawerClosed,
  };
  await page.close();
  await context.close();
}

await browser.close();
await writeFile(`${out}/package-g-navigation.json`, JSON.stringify(result, null, 2));
console.log(JSON.stringify(result, null, 2));

const failures = [];
if (!result.navigation.adminDenied.pageShowsDenied) failures.push('admin page denial');
if (result.navigation.adminDenied.apiStatus !== 403) failures.push('admin API denial');
if (!result.navigation.desktopKeyboard.breadcrumbVisible) failures.push('breadcrumbs');
if (result.navigation.desktopKeyboard.currentCrumb !== laptop.name) failures.push('breadcrumb current');
if (!result.navigation.desktopKeyboard.primaryNavVisible) failures.push('primary nav');
if (result.navigation.desktopKeyboard.darkTheme !== 'dark') failures.push('keyboard dark theme');
if (result.navigation.desktopKeyboard.lightTheme !== 'light') failures.push('keyboard light theme');
if (!result.navigation.desktopKeyboard.escapeClosed) failures.push('theme menu escape');
if (!result.navigation.desktopKeyboard.focusReturnedToTrigger) failures.push('theme focus return');
if (result.navigation.mobile.lightTheme !== 'light') failures.push('mobile light theme');
if (result.navigation.mobile.darkTheme !== 'dark') failures.push('mobile dark theme');
if (result.navigation.mobile.overflowLightPx > 1) failures.push('mobile light overflow');
if (result.navigation.mobile.overflowDarkPx > 1) failures.push('mobile dark overflow');
if (!result.navigation.mobile.drawerHasShop) failures.push('mobile drawer');
if (!result.navigation.mobile.drawerClosedOnEscape) failures.push('mobile drawer escape');
if (errors.length > 0) failures.push('console errors');

if (failures.length > 0) {
  console.error('FAILED:', failures.join(' | '));
  process.exitCode = 1;
} else {
  console.log('PASS package G journeys 6-8 navigation/access');
}
