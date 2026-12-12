import { expect, type APIRequestContext, type Page } from '@playwright/test';
import { execFileSync } from 'node:child_process';
import { readdirSync, readFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';

export const API = 'http://localhost:5080';
export const PASSWORD = 'Phase10-E2E-pass!';
export const SESSION_KEY = 'techwise.session';

export interface Session {
  accessToken: string;
  tokenType: string;
  expiresAtUtc: string;
  refreshToken?: string;
  refreshTokenExpiresAtUtc?: string;
  user: {
    userId: string;
    email: string;
    displayName: string;
    roles: string[];
  };
}

let sequence = 0;

export function uniqueEmail(prefix: string): string {
  sequence += 1;
  return `e2e.${prefix}.${Date.now()}.${sequence}@techwise.test`;
}

export async function register(
  request: APIRequestContext,
  email: string,
  displayName = 'E2E Person',
): Promise<Session> {
  const response = await request.post(`${API}/api/v1/auth/register`, {
    data: { email, displayName, password: PASSWORD },
  });

  expect(response.ok(), `register ${email}: ${response.status()} ${await response.text()}`).toBeTruthy();
  return response.json();
}

export async function signIn(
  request: APIRequestContext,
  email: string,
): Promise<Session> {
  const response = await request.post(`${API}/api/v1/auth/sign-in`, {
    data: { email, password: PASSWORD },
  });

  expect(response.ok(), `sign in ${email}: ${response.status()} ${await response.text()}`).toBeTruthy();
  return response.json();
}

export async function newUser(
  request: APIRequestContext,
  prefix: string,
  role?: string,
): Promise<{ email: string; session: Session }> {
  const email = uniqueEmail(prefix);
  await register(request, email);

  // The access token is minted before the extra role exists, so sign in again afterwards.
  if (role) {
    grantRole(email, role);
  }

  return { email, session: await signIn(request, email) };
}

/**
 * Grants a role directly in the local development database. There is no seeded administrator and no
 * dev-only role bootstrap endpoint, so the E2E fixture performs the same insert an administrator
 * would. This is local test setup, not a production path.
 */
export function grantRole(email: string, role: string): void {
  // The acceptance run points this at the dedicated clone so the owner's demo database is untouched.
  const database = process.env.TECHWISE_E2E_DB ?? 'TechWise';
  const sql = `
IF NOT EXISTS (
  SELECT 1
  FROM dbo.UserRoleAssignments ura
  JOIN dbo.Users u ON u.UserId = ura.UserId
  JOIN dbo.Roles r ON r.RoleId = ura.RoleId
  WHERE u.ContactEmail = '${email.replace(/'/g, "''")}' AND r.RoleCode = '${role.replace(/'/g, "''")}' AND ura.EndedAt IS NULL
)
INSERT INTO dbo.UserRoleAssignments (UserRoleAssignmentId, UserId, RoleId, AssignedAt)
SELECT NEWID(), u.UserId, r.RoleId, SYSDATETIMEOFFSET()
FROM dbo.Users u
JOIN dbo.Roles r ON r.RoleCode = '${role.replace(/'/g, "''")}'
WHERE u.ContactEmail = '${email.replace(/'/g, "''")}';
`;

  execFileSync(
    'sqlcmd',
    ['-S', '(localdb)\\MSSQLLocalDB', '-d', database, '-b', '-Q', `SET QUOTED_IDENTIFIER ON; SET ANSI_NULLS ON; SET NOCOUNT ON; ${sql}`],
    { stdio: 'pipe' },
  );
}

export async function injectSession(page: Page, session: Session): Promise<void> {
  await page.addInitScript(
    ([key, value]) => window.sessionStorage.setItem(key, value),
    [SESSION_KEY, JSON.stringify(session)] as const,
  );
}

export async function openAs(page: Page, session: Session, path: string): Promise<void> {
  await injectSession(page, session);
  await page.goto(path);
}

export function readLatestResetLink(email: string): string {
  const directory = join(tmpdir(), 'techwise-dev-outbox');
  const files = readdirSync(directory)
    .filter((file) => file.endsWith('.eml'))
    .sort()
    .reverse();

  for (const file of files) {
    const content = readFileSync(join(directory, file), 'utf8');

    if (!content.includes(email)) {
      continue;
    }

    // The development message is quoted-printable; reset links stay on one line in practice.
    const match = content.match(/https?:\/\/[^\s"<>]+\/reset-password\?token=[^\s"<>]+/i);

    if (match) {
      return match[0].replace(/=\r?\n/g, '');
    }
  }

  throw new Error(`No reset message for ${email} in ${directory}`);
}

export async function checkoutFirstLaptop(
  request: APIRequestContext,
  session: Session,
): Promise<{ orderId: string; productId: string; productName: string; assetId: string }> {
  const catalogue = await request.get(`${API}/api/v1/catalog/products?category=laptops&page=1&pageSize=1`);
  expect(catalogue.ok()).toBeTruthy();
  const page = await catalogue.json();
  const product = page.items[0].product;

  const cart = await request.post(`${API}/api/v1/commerce/cart/items`, {
    headers: { Authorization: `Bearer ${session.accessToken}` },
    data: { productId: product.productId, quantity: 1 },
  });
  expect(cart.ok(), await cart.text()).toBeTruthy();

  const checkout = await request.post(`${API}/api/v1/commerce/checkout`, {
    headers: { Authorization: `Bearer ${session.accessToken}` },
    data: {
      idempotencyKey: `e2e-${Date.now()}-${sequence}`,
      paymentMethodCode: 'Online',
      deliveryAddress: '12 E2E Street, Cairo, Egypt',
    },
  });
  expect(checkout.ok(), await checkout.text()).toBeTruthy();
  const body = await checkout.json();

  return {
    orderId: body.order.orderId,
    productId: product.productId,
    productName: product.name,
    assetId: await currentAssetId(request, session, product.productId),
  };
}

export async function currentAssetId(
  request: APIRequestContext,
  session: Session,
  productId: string,
): Promise<string> {
  const response = await request.get(`${API}/api/v1/ownership/assets`, {
    headers: { Authorization: `Bearer ${session.accessToken}` },
  });
  expect(response.ok()).toBeTruthy();
  const assets = await response.json();
  return assets.find((asset: { productId: string }) => asset.productId === productId).productAssetId;
}
