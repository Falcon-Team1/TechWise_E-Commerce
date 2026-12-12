import { chromium } from '@playwright/test';

const BASE = 'http://localhost:5173';
const routes = [
  ['landing', '/'],
  ['home', '/home'],
  ['hardware-laptops', '/hardware?category=laptops'],
  ['hardware-books', '/hardware?category=books'],
  ['search', '/search'],
  ['sign-in', '/sign-in'],
  ['market', '/market'],
];
const q = encodeURIComponent('عايز لابتوب للجامعة ويكون مناسب للألعاب والمذاكرة، وميزانيتي 60000 جنيه');
routes.push(['search-results', `/search-results?q=${q}`]);

const browser = await chromium.launch();
const report = { zoom720: [], mobileFilters: {}, mobileDock: null };

for (const theme of ['light', 'dark']) {
  const context = await browser.newContext({
    viewport: { width: 720, height: 900 },
    colorScheme: theme,
  });
  await context.addInitScript(
    ([key, value]) => window.localStorage.setItem(key, value),
    ['techwise.theme', theme],
  );
  const page = await context.newPage();
  for (const [name, path] of routes) {
    await page.goto(`${BASE}${path}`, { waitUntil: 'domcontentloaded' });
    await page.waitForLoadState('networkidle').catch(() => {});
    await page.waitForTimeout(1000);
    const measure = await page.evaluate(() => ({
      scroll: document.documentElement.scrollWidth,
      client: document.documentElement.clientWidth,
      bodyScroll: document.body.scrollWidth,
    }));
    report.zoom720.push({ theme, name, ...measure, overflow: measure.scroll > measure.client + 1 });
  }
  await context.close();
}

// Mobile filter disclosure at 390 px.
{
  const context = await browser.newContext({
    viewport: { width: 390, height: 844 },
    colorScheme: 'light',
  });
  await context.addInitScript(
    ([key, value]) => window.localStorage.setItem(key, value),
    ['techwise.theme', 'light'],
  );
  const page = await context.newPage();
  await page.goto(`${BASE}/hardware?category=laptops`, { waitUntil: 'domcontentloaded' });
  await page.waitForLoadState('networkidle').catch(() => {});
  await page.waitForTimeout(1500);

  const aside = page.locator('#category-filters');
  const toggle = page.getByRole('button', { name: /^Filters/ });
  report.mobileFilters.closedDisplay = await aside.evaluate((el) => getComputedStyle(el).display);
  report.mobileFilters.toggleVisible = await toggle.isVisible();
  report.mobileFilters.toggleExpanded = await toggle.getAttribute('aria-expanded');
  await page.screenshot({
    path: 'C:/Users/elsha/AppData/Local/Temp/opencode/mobile-filters-closed.png',
  });

  await toggle.click();
  await page.waitForTimeout(300);
  report.mobileFilters.openDisplay = await aside.evaluate((el) => getComputedStyle(el).display);
  report.mobileFilters.toggleExpandedAfter = await toggle.getAttribute('aria-expanded');
  await page.screenshot({
    path: 'C:/Users/elsha/AppData/Local/Temp/opencode/mobile-filters-open.png',
  });

  await context.close();
}

await browser.close();
console.log(JSON.stringify(report, null, 2));
