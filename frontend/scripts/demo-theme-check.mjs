import { chromium } from 'playwright';

const APP = 'http://localhost:5173';
const out = 'D:/Projects/DEPI-Round5-Project/TechWise Web Application/docs/agent-progress/demo-sprint';
const browser = await chromium.launch({ headless: true });
const page = await browser.newPage({ viewport: { width: 1440, height: 1000 } });
const errors = [];
page.on('pageerror', (e) => errors.push('pageerror: ' + e.message));
page.on('console', (m) => { if (m.type() === 'error') errors.push('console: ' + m.text()); });

async function shot(name) {
  await page.screenshot({ path: `${out}/${name}.png`, fullPage: true });
}

await page.goto(`${APP}/home`, { waitUntil: 'networkidle' });
await page.evaluate(() => localStorage.setItem('techwise.theme', 'light'));
await page.reload({ waitUntil: 'networkidle' });
await page.waitForTimeout(600);
const light = await page.evaluate(() => ({
  theme: document.documentElement.dataset.theme,
  bg: getComputedStyle(document.body).backgroundColor,
  hero: getComputedStyle(document.querySelector('section[aria-labelledby="home-title"]')).backgroundColor,
}));
await shot('theme-home-light');

await page.getByRole('button', { name: /Theme:/ }).click();
const menuOpen = await page.getByRole('menu', { name: 'Colour theme' }).isVisible();
await page.getByRole('menuitemradio', { name: 'Dark' }).click();
await page.waitForTimeout(700);
const dark = await page.evaluate(() => ({
  theme: document.documentElement.dataset.theme,
  stored: localStorage.getItem('techwise.theme'),
  bg: getComputedStyle(document.body).backgroundColor,
  ink: getComputedStyle(document.body).color,
}));
await shot('theme-home-dark');

await page.reload({ waitUntil: 'networkidle' });
await page.waitForTimeout(500);
const persisted = await page.evaluate(() => document.documentElement.dataset.theme);

await page.goto(`${APP}/sign-in`, { waitUntil: 'networkidle' });
await page.waitForTimeout(300);
await shot('theme-signin-dark');

await page.goto(`${APP}/hardware`, { waitUntil: 'networkidle' });
await page.waitForTimeout(900);
await shot('theme-shop-dark');

const breadcrumbs = await page.locator('nav[aria-label="Breadcrumb"]').innerText().catch(() => '');

// Mobile
await page.setViewportSize({ width: 390, height: 900 });
await page.goto(`${APP}/home`, { waitUntil: 'networkidle' });
await page.waitForTimeout(500);
await shot('theme-home-dark-390');

// Verify no horizontal overflow at 390.
const overflow = await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth);

console.log(JSON.stringify({ light, menuOpen, dark, persisted, breadcrumbs, overflow, errors }, null, 2));
await browser.close();
