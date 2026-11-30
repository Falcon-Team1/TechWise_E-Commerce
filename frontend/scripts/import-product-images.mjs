/**
 * Controlled product-image import.
 *
 * Fetches a small, fixed set of freely licensed photographs from the Openverse index
 * (StockSnap, Flickr and similar providers), stores them as local public assets, and writes the
 * attribution manifest used by the Image credits page. This is a run-once development tool: the
 * application never scrapes or hotlinks a third-party site at runtime.
 *
 * Usage: node scripts/import-product-images.mjs
 */
import { mkdir, readFile, writeFile } from 'node:fs/promises';
import { dirname, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const here = dirname(fileURLToPath(import.meta.url));
const outputDirectory = resolve(here, '../public/products');
const manifestPath = resolve(here, '../public/products/SOURCES.json');
const typedManifestPath = resolve(here, '../src/features/shop/productImageSources.ts');

const searches = [
  { categoryCode: 'laptops', queries: ['laptop desk', 'laptop computer', 'macbook'], count: 3 },
  { categoryCode: 'smartphones', queries: ['iphone', 'smartphone', 'mobile phone'], count: 3 },
  { categoryCode: 'tablets', queries: ['ipad', 'tablet computer'], count: 3 },
  { categoryCode: 'monitors', queries: ['computer monitor', 'desktop monitor'], count: 3 },
  { categoryCode: 'headphones', queries: ['headphones', 'headset audio'], count: 3 },
  { categoryCode: 'washing_machines', queries: ['washing machine', 'washer dryer'], count: 3 },
  { categoryCode: 'clothing', queries: ['clothes shirts', 'clothes sweaters', 'fashion clothes'], count: 3, source: 'stocksnap' },
  { categoryCode: 'furniture', queries: ['vintage chair', 'table chairs'], count: 3, source: 'stocksnap' },
  { categoryCode: 'beauty', queries: ['skincare', 'cosmetics'], count: 3 },
];

const blockedWords = [
  'logo', 'icon', 'diagram', 'drawing', 'illustration', 'vector', 'map', 'poster',
  'advert', 'screenshot',   'patent', 'sketch', 'painting', 'postage', 'cartoon', 'clipart',
  'disassembled', 'teardown', 'repair', 'circuit', 'macro', 'close-up of port',
  'broken', 'hose', 'cat', 'reflection', 'back of', 'packaging', 'catalogue scan',
];

function clean(value) {
  return value ? value.replace(/\s+/g, ' ').trim() : null;
}

function usable(image) {
  const text = `${image.title ?? ''} ${image.description ?? ''} ${(image.tags ?? []).map((tag) => tag.name).join(' ')}`.toLowerCase();

  if (!image.url || !image.license) {
    return false;
  }

  const type = (image.filetype ?? '').toLowerCase();
  const path = String(image.url).split('?')[0].toLowerCase();
  const looksLikeImage = ['jpg', 'jpeg', 'png'].includes(type)
    || /\.(jpe?g|png)$/.test(path);

  if (!looksLikeImage) {
    return false;
  }

  if (image.width != null && image.width < 640) {
    return false;
  }

  if (image.height != null && image.height < 420) {
    return false;
  }

  if (image.filesize != null && image.filesize < 18000) {
    return false;
  }

  return !blockedWords.some((word) => text.includes(word));
}

const sleep = (ms) => new Promise((resolveSleep) => setTimeout(resolveSleep, ms));

async function searchOpenverse(query, source) {
  const params = {
    q: query,
    license: 'cc0,pdm,by,by-sa',
    page_size: '20',
    mature: 'false',
  };

  if (source) {
    params.source = source;
  }

  const url = new URL('https://api.openverse.org/v1/images/');
  url.search = new URLSearchParams(params).toString();

  for (let attempt = 1; attempt <= 3; attempt++) {
    try {
      const response = await fetch(url, {
        headers: { 'User-Agent': 'TechWiseDemoImageImport/1.0 (educational project)' },
      });

      if (!response.ok) {
        throw new Error(`status ${response.status}`);
      }

      const payload = await response.json();
      return payload.results ?? [];
    } catch (error) {
      if (attempt === 3) {
        console.warn(`Search "${query}" failed: ${error.message}`);
        return [];
      }

      await sleep(700 * attempt);
    }
  }

  return [];
}

async function download(image) {
  const candidates = [image.url, image.thumbnail].filter(Boolean);

  for (const candidate of candidates) {
    try {
      const response = await fetch(candidate, {
        headers: { 'User-Agent': 'TechWiseDemoImageImport/1.0 (educational project)' },
      });

      if (!response.ok) {
        continue;
      }

      const bytes = Buffer.from(await response.arrayBuffer());

      if (bytes.length >= 12000) {
        return bytes;
      }
    } catch {
      // Try the next candidate URL.
    }
  }

  return null;
}

async function run() {
  await mkdir(outputDirectory, { recursive: true });

  const requested = process.env.CATEGORIES?.split(',').map((value) => value.trim()).filter(Boolean);
  const activeSearches = requested?.length
    ? searches.filter((search) => requested.includes(search.categoryCode))
    : searches;

  let existing = [];

  if (requested?.length) {
    try {
      existing = JSON.parse(await readFile(manifestPath, 'utf8'));
    } catch {
      existing = [];
    }

    existing = existing.filter((source) => !requested.includes(source.categoryCode));
  }

  const used = new Set();
  const usedTitles = new Set();
  const sources = [...existing];

  for (const search of activeSearches) {
    let picked = 0;

    for (const query of search.queries) {
      if (picked >= search.count) {
        break;
      }

      const images = (await searchOpenverse(query, search.source)).filter(usable);
      await sleep(400);

      for (const image of images) {
        if (picked >= search.count) {
          break;
        }

        const titleKey = (clean(image.title) ?? '').toLowerCase();

        if (used.has(image.id) || (titleKey.length > 0 && usedTitles.has(titleKey))) {
          continue;
        }

        const bytes = await download(image);

        if (!bytes) {
          continue;
        }

        const isPng = (image.filetype ?? '').toLowerCase() === 'png';
        const file = `${search.categoryCode}-${picked + 1}.${isPng ? 'png' : 'jpg'}`;
        await writeFile(resolve(outputDirectory, file), bytes);

        used.add(image.id);
        if (titleKey.length > 0) {
          usedTitles.add(titleKey);
        }
        picked += 1;

        sources.push({
          categoryCode: search.categoryCode,
          file,
          title: clean(image.title) ?? file,
          sourcePage: image.foreign_landing_url,
          license: image.license.toUpperCase(),
          licenseUrl: image.license_url ?? null,
          author: clean(image.creator) ?? 'Unknown',
          provider: image.provider ?? null,
          importedAt: new Date().toISOString().slice(0, 10),
          note: 'Illustrative category photograph from a free-licence source; not a photograph of the demo product.',
        });

        console.log(`${search.categoryCode}: ${image.title} (${image.provider})`);
      }
    }

    if (picked === 0) {
      console.warn(`No usable image found for ${search.categoryCode}`);
    }
  }

  await writeFile(manifestPath, `${JSON.stringify(sources, null, 2)}\n`);

  const typed = `// Generated by scripts/import-product-images.mjs. Do not edit by hand.\nexport interface ProductImageSource {\n  categoryCode: string;\n  file: string;\n  title: string;\n  sourcePage: string;\n  license: string;\n  licenseUrl: string | null;\n  author: string;\n  provider: string | null;\n  importedAt: string;\n  note: string;\n}\n\nexport const productImageSources: ProductImageSource[] = ${JSON.stringify(sources, null, 2)};\n`;
  await writeFile(typedManifestPath, typed);

  console.log(`\nImported ${sources.length} images with attribution metadata.`);
}

await run();
