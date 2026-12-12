import { chromium } from 'playwright';

const APP = 'http://localhost:5173';
const out = 'D:/Projects/DEPI-Round5-Project/TechWise Web Application/docs/agent-progress/demo-sprint';
const browser = await chromium.launch({ headless: true });
const page = await browser.newPage({ viewport: { width: 1440, height: 1000 } });
const errors = [];
page.on('pageerror', (e) => errors.push(e.message));
page.on('console', (m) => {
  if (m.type() === 'error') errors.push(m.text());
});

function contrast(hexA, hexB) {
  const lum = (hex) => {
    const v = hex.replace('#', '');
    const full = v.length === 3 ? v.split('').map((c) => c + c).join('') : v;
    const [r, g, b] = [0, 2, 4].map((i) => parseInt(full.slice(i, i + 2), 16) / 255);
    const lin = (c) => (c <= 0.03928 ? c / 12.92 : ((c + 0.055) / 1.055) ** 2.4);
    return 0.2126 * lin(r) + 0.7152 * lin(g) + 0.0722 * lin(b);
  };
  const [a, b] = [lum(hexA), lum(hexB)].sort((x, y) => y - x);
  return Math.round(((a + 0.05) / (b + 0.05)) * 100) / 100;
}

const result = { errors, light: {}, dark: {}, signIn: {}, motion: {} };

for (const mode of ['light', 'dark']) {
  await page.goto(`${APP}/home`, { waitUntil: 'networkidle' });
  await page.evaluate((m) => localStorage.setItem('techwise.theme', m), mode);
  await page.reload({ waitUntil: 'networkidle' });
  const vars = await page.evaluate(() => {
    const s = getComputedStyle(document.documentElement);
    return {
      primary: s.getPropertyValue('--primary').trim(),
      onPrimary: s.getPropertyValue('--on-primary').trim(),
      accentInk: s.getPropertyValue('--accent-ink').trim(),
      primarySoft: s.getPropertyValue('--primary-soft').trim(),
      surface: s.getPropertyValue('--surface').trim(),
      ink: s.getPropertyValue('--ink').trim(),
      ink2: s.getPropertyValue('--ink-2').trim(),
      bg: s.getPropertyValue('--bg').trim(),
    };
  });
  result[mode] = {
    vars,
    contrast: {
      primaryOnSurface: contrast(vars.primary, vars.surface),
      onPrimary: contrast(vars.onPrimary, vars.primary),
      body: contrast(vars.ink, vars.bg),
      muted: contrast(vars.ink2, vars.bg),
    },
  };
}

// Sign-in: labels, password toggle, error placement, forgot-password link.
await page.goto(`${APP}/sign-in`, { waitUntil: 'networkidle' });
await page.waitForTimeout(250);
const email = page.getByLabel(/email/i).first();
const password = page.getByLabel(/^password/i).first();
result.signIn.labels = {
  email: await email.count(),
  password: await password.count(),
};
result.signIn.passwordTypeBefore = await password.getAttribute('type');
const toggle = page.getByRole('button', { name: /show password/i });
result.signIn.toggleVisible = await toggle.isVisible().catch(() => false);
if (result.signIn.toggleVisible) {
  await toggle.click();
  result.signIn.passwordTypeAfter = await password.getAttribute('type');
}
result.signIn.forgotLink = await page.getByRole('link', { name: /forgot/i }).count();

// Invalid credentials produce a visible, in-flow error.
await email.fill('nobody@example.invalid');
await password.fill('not-the-password-123');
await page.getByRole('button', { name: /^sign in$/i }).click();
await page.waitForTimeout(1200);
result.signIn.errorRole = await page.locator('[role="alert"]').allInnerTexts();
await page.screenshot({ path: `${out}/gatec-signin-error-1440.png`, fullPage: true });

// Reduced motion keeps the route transition instant.
await page.emulateMedia({ reducedMotion: 'reduce' });
await page.goto(`${APP}/hardware`, { waitUntil: 'networkidle' });
result.motion.reduced = await page.evaluate(() => {
  const el = document.querySelector('.route-enter');
  return el ? getComputedStyle(el).animationDuration : null;
});
await page.emulateMedia({ reducedMotion: 'no-preference' });
await page.goto(`${APP}/home`, { waitUntil: 'networkidle' });
result.motion.normal = await page.evaluate(() => {
  const el = document.querySelector('.route-enter');
  return el ? getComputedStyle(el).animationDuration : null;
});

console.log(JSON.stringify(result, null, 2));
await browser.close();
