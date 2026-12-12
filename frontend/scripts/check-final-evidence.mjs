import { writeFileSync } from 'node:fs';

const API = 'http://localhost:5080';
const out = { capturedAt: new Date().toISOString() };

async function get(path) {
  const response = await fetch(`${API}${path}`);
  if (!response.ok) throw new Error(`GET ${path}: ${response.status}`);
  return response.json();
}

async function post(path, body) {
  const response = await fetch(`${API}${path}`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json; charset=utf-8' },
    body: JSON.stringify(body),
  });
  if (!response.ok) throw new Error(`POST ${path}: ${response.status} ${await response.text()}`);
  return response.json();
}

const categories = ['laptops', 'monitors', 'headphones', 'books', 'beauty', 'home_kitchen', 'sports_outdoor'];
out.catalogue = { total: null, categories: {} };
for (const category of categories) {
  const page = await get(`/api/v1/catalog/products?category=${category}&pageSize=50`);
  const items = page.items.map((entry) => entry.product);
  out.catalogue.categories[category] = {
    total: page.total,
    distinctIds: new Set(items.map((item) => item.productId)).size,
    images: items.filter((item) => item.images?.length > 0).length,
    closeoutImages: items.filter((item) =>
      item.images?.some((image) => String(image.imageUrl).includes('/catalogue/closeout-')),
    ).length,
    currencies: [...new Set(items.map((item) => item.currencyCode))],
    sampleNames: items.slice(0, 3).map((item) => item.name),
  };
}
const all = await get('/api/v1/catalog/products?pageSize=1');
out.catalogue.total = all.total;

const metadata = await get('/api/v1/catalog/filter-metadata?category=laptops');
const battery = metadata.facets.find((facet) => facet.attributeCode === 'battery_wh');
out.batteryFacet = battery
  ? { min: battery.min, max: battery.max, values: battery.numericOptions }
  : null;

const gt16 = await get('/api/v1/catalog/products?category=laptops&attr=ram_gb:gt:16&pageSize=50');
const gte16 = await get('/api/v1/catalog/products?category=laptops&attr=ram_gb:gte:16&pageSize=50');
const gt512 = await get('/api/v1/catalog/products?category=laptops&attr=storage_gb:gt:512&pageSize=50');
const gte512 = await get('/api/v1/catalog/products?category=laptops&attr=storage_gb:gte:512&pageSize=50');
out.strictOperators = {
  ramGt16: { total: gt16.total, names: gt16.items.map((entry) => entry.product.name) },
  ramGte16: { total: gte16.total },
  storageGt512: { total: gt512.total, names: gt512.items.map((entry) => entry.product.name) },
  storageGte512: { total: gte512.total },
};

for (const [key, query] of Object.entries({
  exactName: 'The Shining',
  exactIsbn: '9780345806789',
  student:
    'أنا طالب جامعة، باخد اللاب معايا المحاضرات كل يوم وبتنقل بيه كتير، وفي نفس الوقت بلعب ألعاب وعايز حاجة مناسبة للاتنين.',
  studentWithBudget: 'عايز لابتوب للجامعة ويكون مناسب للألعاب والمذاكرة، وميزانيتي 60000 جنيه',
  headphones: 'عايز سماعات عازلة للضوضاء بميزانية 2000 جنيه',
})) {
  const response = await post('/api/v1/search', { text: query });
  out[key] = {
    executedBy: response.executedBy,
    fallbackReason: response.fallbackReason ?? null,
    total: response.results?.total ?? null,
    category: response.interpretation?.requirements?.categoryCode ?? null,
    interpretation: response.interpretation?.explanation ?? null,
    groups: (response.discovery?.groups ?? []).map((group) => ({
      key: group.key,
      title: group.title,
      count: group.items.length,
      items: group.items.map((item) => ({ name: item.name, bestFor: item.bestFor })),
    })),
    note: response.discovery?.note ?? null,
  };
}

writeFileSync('C:/Users/elsha/AppData/Local/Temp/opencode/final-evidence.json', JSON.stringify(out, null, 2));
console.log(JSON.stringify(out, null, 2));
