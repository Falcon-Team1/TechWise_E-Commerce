import { chromium } from 'playwright';

const API = 'http://localhost:5080';
const APP = 'http://localhost:5173';
const PASSWORD = 'Phase10-E2E-pass!';
const outDir = 'D:/Projects/DEPI-Round5-Project/TechWise Web Application/docs/agent-progress/demo-sprint';

const email = `demo.choice.${Date.now()}@techwise.test`;
const reg = await fetch(`${API}/api/v1/auth/register`, {
  method: 'POST', headers: { 'Content-Type': 'application/json' },
  body: JSON.stringify({ email, displayName: 'Demo Choice', password: PASSWORD }),
});
if (!reg.ok) throw new Error(`register ${reg.status}: ${await reg.text()}`);
const session = await reg.json();

const catalogue = await (await fetch(`${API}/api/v1/catalog/products?category=laptops&page=1&pageSize=4`)).json();
const ids = catalogue.items.slice(0, 2).map((i) => i.product.productId);
const names = catalogue.items.slice(0, 2).map((i) => i.product.name);

const browser = await chromium.launch({ headless: true });
const page = await browser.newPage({ viewport: { width: 1440, height: 1100 } });
const errors = [];
page.on('pageerror', (e) => errors.push(e.message));
page.on('console', (m) => { if (m.type() === 'error') errors.push(m.text()); });
await page.addInitScript(([key, value]) => window.sessionStorage.setItem(key, value), ['techwise.session', JSON.stringify(session)]);

const interview = page.waitForResponse((r) => r.url().includes('/api/v1/decision/interview'), { timeout: 90000 }).catch(() => null);
await page.goto(`${APP}/compare?ids=${ids.join(',')}`, { waitUntil: 'networkidle' });
await page.getByRole('button', { name: /Start guided choice/i }).click();
const interviewResp = await interview;
const interviewBody = interviewResp ? await interviewResp.json().catch(() => null) : null;
await page.waitForTimeout(1500);
await page.screenshot({ path: outDir + '/decision-questions.png', fullPage: true });

const result = {
  email,
  ids,
  names,
  interviewStatus: interviewResp?.status() ?? 'no request',
  interviewGeneratedBy: interviewBody?.generatedBy,
  questions: interviewBody?.questions?.map((q) => ({ id: q.id, prompt: q.prompt, kind: q.kind, options: q.options?.length })),
};

// Answer: pick the first option for every single/multiple question, accept range default, type notes.
const recommend = page.waitForResponse((r) => r.url().includes('/api/v1/decision/recommend'), { timeout: 120000 }).catch(() => null);
for (let step = 0; step < 8; step += 1) {
  const panel = page.locator('section[aria-labelledby="assistant-title"]');
  const textbox = panel.getByRole('textbox');
  if (await textbox.count()) {
    const tag = await textbox.first().evaluate((el) => el.tagName + ':' + el.type);
    if (!tag.includes('range')) await textbox.first().fill('I mostly write code and travel twice a week.');
  }
  const radios = panel.getByRole('radio');
  if (await radios.count()) {
    const checked = await panel.locator('input[type=radio]:checked').count();
    if (!checked) await radios.first().check();
  } else {
    const checks = panel.getByRole('checkbox');
    if (await checks.count()) {
      const anyChecked = await panel.locator('input[type=checkbox]:checked').count();
      if (!anyChecked) await checks.first().check();
    }
  }
  // Handle select buttons rendered for single options (role=button with aria-pressed).
  const optionButtons = panel.locator('button[aria-pressed]');
  if (await optionButtons.count()) {
    const pressed = await panel.locator('button[aria-pressed="true"]').count();
    if (!pressed) await optionButtons.first().click();
  }
  const next = panel.getByRole('button', { name: /^(Next question|Show my recommendation)$/i });
  if (!(await next.count())) break;
  await next.first().click();
  await page.waitForTimeout(700);
  if (await page.getByText(/Leading option:|Leading \(close result\):/i).count()) break;
}

const recommendResp = await recommend;
const recommendBody = recommendResp ? await recommendResp.json().catch(() => null) : null;
await page.waitForTimeout(1500);
result.recommendStatus = recommendResp?.status() ?? 'no request';
result.generatedBy = recommendBody?.explanation?.generatedBy;
result.summary = recommendBody?.explanation?.summary;
result.why = recommendBody?.explanation?.why;
result.tradeOffs = recommendBody?.explanation?.tradeOffs;
result.recommendedProductName = recommendBody?.outcome?.recommendedProductName;
await page.screenshot({ path: outDir + '/decision-result.png', fullPage: true });

// Save the comparison and reopen from /account after refresh.
const saveBtn = page.getByRole('button', { name: /Save comparison/i });
if (await saveBtn.count()) {
  await saveBtn.first().click();
  await page.waitForTimeout(600);
  const nameField = page.getByLabel(/Name/i).first();
  if (await nameField.count()) await nameField.fill('Demo laptop shortlist');
  const dialogSave = page.getByRole('dialog').getByRole('button', { name: /^Save/i });
  if (await dialogSave.count()) {
    const saved = page.waitForResponse((r) => r.url().includes('/api/v1/comparisons/saved') && r.request().method() === 'POST', { timeout: 30000 }).catch(() => null);
    await dialogSave.first().click();
    result.saveStatus = (await saved)?.status() ?? 'no request';
  }
}
await page.goto(`${APP}/account`, { waitUntil: 'networkidle' });
await page.reload({ waitUntil: 'networkidle' });
await page.waitForTimeout(1200);
const accountText = await page.locator('body').innerText();
result.accountShowsSaved = accountText.includes('Demo laptop shortlist');
await page.screenshot({ path: outDir + '/account-saved-decision.png', fullPage: true });

result.errors = errors;
console.log(JSON.stringify(result, null, 2));
await browser.close();
