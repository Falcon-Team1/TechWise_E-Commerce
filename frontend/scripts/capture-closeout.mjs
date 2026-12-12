import { chromium } from '@playwright/test';
import { mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const BASE = 'http://localhost:5173';
const API = 'http://localhost:5080';
const OUT = resolve('../docs/agent-progress/final-closeout/screenshots');
const SESSION_KEY = 'techwise.session';

const STUDENT_QUERY =
  'أنا طالب جامعة، باخد اللاب معايا المحاضرات كل يوم وبتنقل بيه كتير، وفي نفس الوقت بلعب ألعاب وعايز حاجة مناسبة للاتنين.';
const HEADPHONE_QUERY = 'عايز سماعات عازلة للضوضاء بميزانية 2000 جنيه';

async function getJson(path) {
  const response = await fetch(`${API}${path}`);
  if (!response.ok) throw new Error(`GET ${path}: ${response.status}`);
  return response.json();
}

async function signIn(email, password) {
  const response = await fetch(`${API}/api/v1/auth/sign-in`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ email, password }),
  });
  if (!response.ok) throw new Error(`sign-in ${email}: ${response.status} ${await response.text()}`);
  return response.json();
}

const books = await getJson('/api/v1/catalog/products?category=books&pageSize=5');
const laptops = await getJson('/api/v1/catalog/products?category=laptops&pageSize=5');
const listings = await getJson('/api/v1/marketplace/listings');

const bookId = books.items[0].product.productId;
const laptopIds = laptops.items.slice(0, 2).map((item) => item.product.productId);
const bookName = books.items[0].product.name;
const listingId = listings[0]?.resaleListingId;

const seller = await signIn('layla.hassan@demo.techwise.dev', 'Demo1234!');
const buyer = await signIn('omar.saleh@demo.techwise.dev', 'Demo1234!');
const reviewer = await signIn('reviewer@demo.techwise.dev', 'Demo1234!');

let admin = null;
if (process.env.ADMIN_EMAIL) {
  admin = await signIn(process.env.ADMIN_EMAIL, process.env.ADMIN_PASSWORD ?? 'Phase10-E2E-pass!');
}

const sessions = { public: null, buyer, seller, reviewer, admin };

const routes = [
  ['landing', '/', 'public'],
  ['home', '/home', 'public'],
  ['search-empty', '/search', 'public'],
  ['search-exact-book', `/search-results?q=${encodeURIComponent(bookName)}`, 'public'],
  ['search-discovery-student', `/search-results?q=${encodeURIComponent(STUDENT_QUERY)}`, 'public'],
  ['search-discovery-egp', `/search-results?q=${encodeURIComponent(HEADPHONE_QUERY)}`, 'public'],
  ['hardware-laptops', '/hardware?category=laptops&attr=ram_gb:gt:16', 'public'],
  ['hardware-books', '/hardware?category=books', 'public'],
  ['product-book', `/product/${bookId}`, 'public'],
  ['product-laptop', `/product/${laptopIds[0]}`, 'public'],
  ['compare', `/compare?ids=${laptopIds.join(',')}`, 'public'],
  ['market', '/market', 'public'],
  ['market-listing', listingId ? `/market/${listingId}` : '/market', 'public'],
  ['sign-in', '/sign-in', 'public'],
  ['cart', '/cart', 'public'],
  ['account', '/account', 'buyer'],
  ['orders', '/orders', 'buyer'],
  ['sell-manage', '/sell/manage', 'seller'],
  ['review', '/review', 'reviewer'],
  ['admin', '/admin', 'admin'],
  ['design-system', '/design-system', 'public'],
  ['diagnostics', '/diagnostics', 'public'],
  ['onboarding-redirect', '/onboarding', 'public'],
];

const states = [
  ['state-nav-drawer', '/home', 'public', 0],
  ['state-product-fit', `/product/${laptopIds[0]}`, 'public', 1],
  ['state-compare-decision', `/compare?ids=${laptopIds.join(',')}`, 'public', 2],
];

const viewports = [
  ['desktop', { width: 1440, height: 900 }],
  ['mobile', { width: 390, height: 844 }],
];

const browser = await chromium.launch();

for (const theme of ['light', 'dark']) {
  for (const [viewportName, viewport] of viewports) {
    const directory = resolve(OUT, `${theme}-${viewportName}`);
    mkdirSync(directory, { recursive: true });

    const context = await browser.newContext({
      viewport,
      deviceScaleFactor: 1,
      colorScheme: theme,
      reducedMotion: 'no-preference',
    });
    await context.addInitScript(
      ([key, value]) => window.localStorage.setItem(key, value),
      ['techwise.theme', theme],
    );

    const pages = new Map();

    async function pageFor(role) {
      if (pages.has(role)) return pages.get(role);
      const page = await context.newPage();
      const session = sessions[role];
      if (session) {
        await page.addInitScript(
          ([key, value]) => window.sessionStorage.setItem(key, value),
          [SESSION_KEY, JSON.stringify(session)],
        );
      }
      pages.set(role, page);
      return page;
    }

    for (const [name, path, role] of routes) {
      if (role === 'admin' && !admin) continue;
      const page = await pageFor(role);
      await page.goto(`${BASE}${path}`, { waitUntil: 'domcontentloaded' });
      await page.waitForLoadState('networkidle').catch(() => {});
      await page.waitForTimeout(1200);
      await page.screenshot({ path: resolve(directory, `${name}.png`) });
      console.log(`${theme}/${viewportName}/${name}`);
    }

    for (const [name, path, role, action] of states) {
      if (viewportName === 'desktop' && name === 'state-nav-drawer') continue;
      if (role === 'admin' && !admin) continue;
      const page = await pageFor(role);
      await page.goto(`${BASE}${path}`, { waitUntil: 'domcontentloaded' });
      await page.waitForLoadState('networkidle').catch(() => {});
      await page.waitForTimeout(900);

      if (action === 0) {
        const menu = page.getByRole('button', { name: 'Open navigation menu' });
        if (await menu.isVisible().catch(() => false)) {
          await menu.click();
          await page.waitForTimeout(400);
        }
      }
      if (action === 1) {
        const fit = page.getByRole('button', { name: /Is this right for me/i });
        if (await fit.isVisible().catch(() => false)) {
          await fit.click();
          await page.waitForTimeout(700);
        }
      }
      if (action === 2) {
        await page.waitForTimeout(600);
        await page.screenshot({ path: resolve(directory, `${name}.png`), fullPage: true });
        console.log(`${theme}/${viewportName}/${name}`);
        continue;
      }

      await page.screenshot({ path: resolve(directory, `${name}.png`) });
      console.log(`${theme}/${viewportName}/${name}`);
    }

    await context.close();
  }
}

await browser.close();
console.log('done');
