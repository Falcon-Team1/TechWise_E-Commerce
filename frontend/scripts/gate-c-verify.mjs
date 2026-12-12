import { chromium } from 'playwright';

const APP = 'http://localhost:5173';
const out = 'D:/Projects/DEPI-Round5-Project/TechWise Web Application/docs/agent-progress/demo-sprint';
const browser = await chromium.launch({ headless: true });
const context = await browser.newContext({ viewport: { width: 1440, height: 1000 } });
const page = await context.newPage();
const errors = [];
page.on('pageerror', (e) => errors.push('pageerror: ' + e.message));
page.on('console', (m) => {
  if (m.type() === 'error') errors.push('console: ' + m.text());
});

const shot = (name) => page.screenshot({ path: `${out}/${name}.png`, fullPage: true });

async function setMode(mode) {
  await page.evaluate((m) => localStorage.setItem('techwise.theme', m), mode);
  await page.reload({ waitUntil: 'networkidle' });
  await page.waitForTimeout(450);
}

const result = { errors, shots: {}, checks: {} };

// ---------- Light theme, desktop ----------
await page.goto(`${APP}/home`, { waitUntil: 'networkidle' });
await setMode('light');
result.checks.lightMode = await page.evaluate(() => ({
  theme: document.documentElement.dataset.theme,
  accent: getComputedStyle(document.documentElement).getPropertyValue('--accent').trim(),
  bodyBg: getComputedStyle(document.body).backgroundColor,
  bodyInk: getComputedStyle(document.body).color,
  colorScheme: document.documentElement.style.colorScheme,
}));
await shot('gatec-home-light-1440');

await page.goto(`${APP}/hardware`, { waitUntil: 'networkidle' });
await page.waitForTimeout(700);
await shot('gatec-shop-light-1440');

// Product page: breadcrumbs + accent primary action.
const firstCard = page.locator('a[href^="/product/"]').first();
const productHref = await firstCard.getAttribute('href');
await page.goto(`${APP}${productHref}`, { waitUntil: 'networkidle' });
await page.waitForTimeout(500);
result.checks.breadcrumbs = await page.evaluate(() => {
  const nav = document.querySelector('nav[aria-label="Breadcrumb"]');
  return {
    text: nav ? nav.innerText.replace(/\n/g, ' ') : null,
    current: nav?.querySelector('[aria-current="page"]')?.textContent ?? null,
    links: Array.from(nav?.querySelectorAll('a') ?? []).map((a) => a.getAttribute('href')),
  };
});
await shot('gatec-product-light-1440');

await page.goto(`${APP}/sign-in`, { waitUntil: 'networkidle' });
await page.waitForTimeout(300);
await shot('gatec-signin-light-1440');

// ---------- Dark theme, desktop ----------
await setMode('dark');
result.checks.darkMode = await page.evaluate(() => ({
  theme: document.documentElement.dataset.theme,
  accent: getComputedStyle(document.documentElement).getPropertyValue('--accent').trim(),
  bodyBg: getComputedStyle(document.body).backgroundColor,
  bodyInk: getComputedStyle(document.body).color,
  colorScheme: document.documentElement.style.colorScheme,
}));
await shot('gatec-signin-dark-1440');

await page.goto(`${APP}/hardware`, { waitUntil: 'networkidle' });
await page.waitForTimeout(700);
await shot('gatec-shop-dark-1440');
await page.goto(`${APP}${productHref}`, { waitUntil: 'networkidle' });
await page.waitForTimeout(500);
await shot('gatec-product-dark-1440');

// ---------- Keyboard: theme menu ----------
await page.goto(`${APP}/home`, { waitUntil: 'networkidle' });
const trigger = page.getByRole('button', { name: /^Theme:/ });
await trigger.focus();
await page.keyboard.press('Enter');
await page.getByRole('menu', { name: 'Colour theme' }).waitFor();
await page.keyboard.press('ArrowDown');
result.checks.keyboardFocus1 = await page.evaluate(() => document.activeElement?.textContent?.trim() ?? null);
await page.keyboard.press('ArrowDown');
result.checks.keyboardFocus2 = await page.evaluate(() => document.activeElement?.textContent?.trim() ?? null);
await page.keyboard.press('Escape');
result.checks.keyboardClosed = (await page.getByRole('menu', { name: 'Colour theme' }).count()) === 0;
result.checks.keyboardReturnsFocus = await page.evaluate(
  () => document.activeElement?.getAttribute('aria-haspopup') === 'menu',
);

// ---------- System mode follows the OS ----------
await page.emulateMedia({ colorScheme: 'dark' });
await setMode('system');
result.checks.systemDark = await page.evaluate(() => document.documentElement.dataset.theme);
await page.emulateMedia({ colorScheme: 'light' });
await page.waitForTimeout(250);
result.checks.systemLight = await page.evaluate(() => document.documentElement.dataset.theme);

// ---------- Reduced motion ----------
await page.emulateMedia({ reducedMotion: 'reduce', colorScheme: 'light' });
await page.reload({ waitUntil: 'networkidle' });
await page.waitForTimeout(300);
result.checks.reducedMotion = await page.evaluate(() => {
  const body = getComputedStyle(document.body);
  const durations = body.transitionDuration.split(',').map((v) => parseFloat(v));
  return { transitionDuration: body.transitionDuration, maxSeconds: Math.max(...durations) };
});

// ---------- Mobile 390, both themes ----------
await page.emulateMedia({ reducedMotion: 'no-preference', colorScheme: 'light' });
await page.setViewportSize({ width: 390, height: 900 });
await setMode('light');
await shot('gatec-home-light-390');
const overflowLight = await page.evaluate(
  () => document.documentElement.scrollWidth - document.documentElement.clientWidth,
);
await page.goto(`${APP}/sign-in`, { waitUntil: 'networkidle' });
await page.waitForTimeout(250);
await shot('gatec-signin-light-390');

await setMode('dark');
await page.goto(`${APP}/home`, { waitUntil: 'networkidle' });
await page.waitForTimeout(400);
await shot('gatec-home-dark-390');
const overflowDark = await page.evaluate(
  () => document.documentElement.scrollWidth - document.documentElement.clientWidth,
);
await page.goto(`${APP}/hardware`, { waitUntil: 'networkidle' });
await page.waitForTimeout(700);
await shot('gatec-shop-dark-390');
const overflowShop = await page.evaluate(
  () => document.documentElement.scrollWidth - document.documentElement.clientWidth,
);

// Native select is named and keyboard reachable.
const sort = page.locator('select').first();
result.checks.select = {
  count: await page.locator('select').count(),
  visible: await sort.isVisible().catch(() => false),
  label: await sort.evaluate((el) => el.getAttribute('aria-label') ?? el.id ?? el.name ?? null).catch(() => null),
};
await sort.focus().catch(() => undefined);
await page.keyboard.press('ArrowDown');
result.checks.selectKeyboard = await page.evaluate(
  () => document.activeElement?.tagName === 'SELECT',
);

result.checks.overflow = { light: overflowLight, dark: overflowDark, shop: overflowShop };

console.log(JSON.stringify(result, null, 2));
await browser.close();
