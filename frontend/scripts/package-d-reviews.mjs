import { chromium } from 'playwright';
import { writeFile } from 'node:fs/promises';

const APP = 'http://localhost:5173';
const productId = '01a224c7-ab3f-7800-ac42-13d52b84ea20';
const out = 'D:/Projects/DEPI-Round5-Project/TechWise Web Application/docs/agent-progress/demo-sprint';

const browser = await chromium.launch({ headless: true });
const page = await browser.newPage({ viewport: { width: 1440, height: 1100 } });
const errors = [];
page.on('pageerror', (error) => errors.push('pageerror: ' + error.message));
page.on('console', (message) => {
  if (message.type() === 'error') errors.push('console: ' + message.text());
});

await page.goto(`${APP}/product/${productId}`, { waitUntil: 'networkidle' });
await page.locator('[class*="reviewList"]').waitFor({ timeout: 20_000 });

const section = page.locator('section').filter({ hasText: 'What owners recorded' }).last();
await section.screenshot({ path: `${out}/packaged-reviews-1440.png` });

const metrics = await page.evaluate(() => {
  const list = document.querySelector('[class*="reviewList"]');
  const lede = document.querySelector('[class*="pageHeaderLede"]');
  const read = (element) => {
    if (!element) return null;
    const style = getComputedStyle(element);
    return {
      fontSize: style.fontSize,
      lineHeight: style.lineHeight,
      fontWeight: style.fontWeight,
      color: style.color,
    };
  };

  return {
    lede: lede ? read(lede) : null,
    ledeSourceClass: lede?.className ?? null,
    reviews: [...(list?.querySelectorAll('li') ?? [])].map((item) => ({
      title: item.querySelector('[class*="reviewTitle"]')?.textContent?.trim() ?? null,
      titleStyle: read(item.querySelector('[class*="reviewTitle"]')),
      meta: item.querySelector('[class*="reviewMeta"]')?.textContent?.trim() ?? null,
      bodyStyle: read(item.querySelector('[class*="reviewBody"]')),
      author: item.querySelector('[class*="reviewAuthor"]')?.textContent?.trim() ?? null,
      authorStyle: read(item.querySelector('[class*="reviewAuthor"]')),
    })),
  };
});

const mobile = await browser.newPage({ viewport: { width: 390, height: 900 } });
await mobile.goto(`${APP}/product/${productId}`, { waitUntil: 'networkidle' });
await mobile.locator('[class*="reviewList"]').waitFor({ timeout: 20_000 });
const mobileSection = mobile.locator('section').filter({ hasText: 'What owners recorded' }).last();
await mobileSection.screenshot({ path: `${out}/packaged-reviews-390.png` });
const mobileOverflow = await mobile.evaluate(
  () => document.documentElement.scrollWidth > document.documentElement.clientWidth,
);

await writeFile(
  `${out}/package-d-reviews.json`,
  JSON.stringify({ metrics, mobileOverflow, errors }, null, 2),
);
console.log(JSON.stringify({ metrics, mobileOverflow, errors }, null, 2));

await browser.close();
