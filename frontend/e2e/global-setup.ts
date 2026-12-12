import { request } from '@playwright/test';

const API = 'http://localhost:5080';

const warmups = [
  '/api/v1/system/health',
  '/api/v1/catalog/categories',
  '/api/v1/catalog/products?category=laptops&page=1&pageSize=8',
  '/api/v1/catalog/filter-metadata?category=laptops',
  '/api/v1/marketplace/listings',
];

/**
 * The API runs with a JIT and an EF model behind LocalDB. Its first catalogue query is much slower
 * than a warm one, and the browser client abandons a request after ten seconds. This setup pays
 * that one-time cost before any browser test starts, so the suite measures the app and not the
 * first-request penalty. It is intentionally not a test: nothing here asserts product data.
 */
export default async function globalSetup(): Promise<void> {
  const context = await request.newContext();

  try {
    const deadline = Date.now() + 90_000;

    for (const path of warmups) {
      let lastError = '';

      while (Date.now() < deadline) {
        try {
          const response = await context.get(`${API}${path}`, { timeout: 20_000 });

          if (response.ok()) {
            break;
          }

          lastError = `${response.status()}`;
        } catch (error) {
          lastError = error instanceof Error ? error.message : String(error);
        }

        await new Promise((resolve) => setTimeout(resolve, 1_000));
      }

      if (Date.now() >= deadline) {
        throw new Error(`Warm-up did not finish for ${path} (${lastError}).`);
      }
    }

    // Warm the first product dossier, its truth view, and the filtered catalogue request shape.
    const catalogue = await context.get(
      `${API}/api/v1/catalog/products?category=laptops&page=1&pageSize=1`,
    );

    if (catalogue.ok()) {
      const body = await catalogue.json();
      const productId = body.items?.[0]?.product?.productId;

      if (productId) {
        await context.get(`${API}/api/v1/catalog/products/${productId}`, { timeout: 30_000 });
        await context.get(`${API}/api/v1/catalog/products/${productId}/truth`, {
          timeout: 30_000,
        });
      }
    }
  } finally {
    await context.dispose();
  }
}
