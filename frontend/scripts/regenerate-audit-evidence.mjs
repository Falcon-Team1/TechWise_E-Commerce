/**
 * Regenerates the two audit evidence CSVs that drifted as the implementation grew:
 *
 *   docs/audit/evidence/frontend-files.csv
 *   docs/audit/evidence/backend-test-coverage.csv
 *
 * The frontend inventory walks `frontend/src` and `frontend/e2e` only. Vitest's old cache under
 * `node_modules/.vitest-cache` used to leak into the file, and that is deliberately excluded here.
 *
 * The backend inventory maps each controller action to a test file only when that test file
 * contains a matching `/api/v1/...` route literal. A match proves the route is referenced, not that
 * every failure mode is asserted, so the status column says ROUTE_REFERENCED rather than TESTED.
 *
 * Usage: node scripts/regenerate-audit-evidence.mjs
 */
import { readdir, readFile, writeFile } from 'node:fs/promises';
import { dirname, extname, join, relative, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const here = dirname(fileURLToPath(import.meta.url));
const repo = resolve(here, '../..');
const evidence = resolve(repo, 'docs/audit/evidence');

const SOURCE_ROOTS = ['frontend/src', 'frontend/e2e'];
const SOURCE_EXTENSIONS = new Set(['.ts', '.tsx', '.css', '.mjs', '.js']);
const IGNORED_DIRECTORIES = new Set(['node_modules', 'dist', 'test-results', 'e2e-report', '.vite']);

async function walk(directory, files = []) {
  let entries;

  try {
    entries = await readdir(directory, { withFileTypes: true });
  } catch {
    return files;
  }

  for (const entry of entries) {
    if (entry.isDirectory()) {
      if (!IGNORED_DIRECTORIES.has(entry.name)) {
        await walk(join(directory, entry.name), files);
      }
      continue;
    }

    if (SOURCE_EXTENSIONS.has(extname(entry.name))) {
      files.push(join(directory, entry.name));
    }
  }

  return files;
}

function toPosix(value) {
  return value.split('\\').join('/');
}

function quote(value) {
  const text = String(value ?? '');

  return /[",\n]/.test(text) ? `"${text.replace(/"/g, '""')}"` : text;
}

function csv(header, rows) {
  return [header.join(','), ...rows.map((row) => row.map(quote).join(','))].join('\n') + '\n';
}

function resolveSpecifier(fromFile, specifier) {
  if (!specifier.startsWith('.')) {
    return null;
  }

  const base = resolve(dirname(fromFile), specifier);
  const candidates = [
    base,
    `${base}.ts`,
    `${base}.tsx`,
    `${base}.js`,
    `${base}.mjs`,
    `${base}.css`,
    join(base, 'index.ts'),
    join(base, 'index.tsx'),
  ];

  // Resolution is attempted against the real filesystem later; the set of known files is enough.
  return candidates;
}

function collectExports(content) {
  const names = new Set();
  const patterns = [
    /export\s+(?:async\s+)?function\s+([A-Za-z0-9_$]+)/g,
    /export\s+const\s+([A-Za-z0-9_$]+)/g,
    /export\s+let\s+([A-Za-z0-9_$]+)/g,
    /export\s+class\s+([A-Za-z0-9_$]+)/g,
    /export\s+interface\s+([A-Za-z0-9_$]+)/g,
    /export\s+type\s+([A-Za-z0-9_$]+)/g,
    /export\s+\{([^}]+)\}/g,
  ];

  for (const pattern of patterns) {
    for (const match of content.matchAll(pattern)) {
      if (pattern.source.includes('\\{')) {
        for (const part of match[1].split(',')) {
          const name = part.trim().split(/\s+as\s+/).pop()?.trim();

          if (name) {
            names.add(name);
          }
        }
      } else {
        names.add(match[1]);
      }
    }
  }

  if (/export\s+default\s+/.test(content)) {
    names.add('default');
  }

  return [...names].join('; ');
}

async function regenerateFrontend() {
  const files = [];

  for (const root of SOURCE_ROOTS) {
    files.push(...(await walk(resolve(repo, root))));
  }

  const known = new Set(files.map((file) => toPosix(relative(repo, file))));
  const byFile = new Map();

  for (const file of files) {
    const key = toPosix(relative(repo, file));
    const content = await readFile(file, 'utf8');
    const staticImports = [];
    const dynamicImports = [];

    for (const match of content.matchAll(/(?:import|export)\s[^'"]*?from\s*['"]([^'"]+)['"]/g)) {
      staticImports.push(match[1]);
    }
    for (const match of content.matchAll(/^\s*import\s*['"]([^'"]+)['"]/gm)) {
      staticImports.push(match[1]);
    }
    for (const match of content.matchAll(/import\(\s*['"]([^'"]+)['"]\s*\)/g)) {
      dynamicImports.push(match[1]);
    }
    // Plain CSS layers are linked with `@import './tokens.css';`, which is not a module import.
    for (const match of content.matchAll(/@import\s+['"]([^'"]+\.css)['"]/g)) {
      staticImports.push(match[1]);
    }

    byFile.set(key, { file, content, staticImports, dynamicImports });
  }

  const incomingStatic = new Map();
  const incomingDynamic = new Map();
  const incomingTests = new Map();

  const record = (map, target, source) => {
    if (!map.has(target)) {
      map.set(target, new Set());
    }
    map.get(target).add(source);
  };

  for (const [sourceKey, entry] of byFile) {
    for (const specifier of entry.staticImports) {
      const candidates = resolveSpecifier(entry.file, specifier);

      if (!candidates) {
        continue;
      }

      for (const candidate of candidates) {
        const key = toPosix(relative(repo, candidate));

        if (known.has(key)) {
          if (key.endsWith('.test.tsx') || key.endsWith('.test.ts')) {
            record(incomingTests, key, sourceKey);
          }
          record(incomingStatic, key, sourceKey);
          break;
        }
      }
    }

    for (const specifier of entry.dynamicImports) {
      const candidates = resolveSpecifier(entry.file, specifier);

      if (!candidates) {
        continue;
      }

      for (const candidate of candidates) {
        const key = toPosix(relative(repo, candidate));

        if (known.has(key)) {
          record(incomingDynamic, key, sourceKey);
          break;
        }
      }
    }
  }

  // Vite boots from index.html, which is outside SOURCE_ROOTS. Attribute the entry module so the
  // app shell is not reported as an orphan.
  const htmlEntry = await readFile(resolve(repo, 'frontend/index.html'), 'utf8').catch(() => '');
  const htmlScripts = [...htmlEntry.matchAll(/src=["']\/?([^"']+\.(?:tsx|ts|js))["']/g)].map((match) => match[1]);

  for (const script of htmlScripts) {
    const key = toPosix(relative(repo, resolve(repo, 'frontend', script)));

    if (known.has(key)) {
      record(incomingStatic, key, 'frontend/index.html');
    }
  }

  // Tests are named by their source file. Attribute each test file to the module it imports.
  const testImporters = new Map();

  for (const [key, entry] of byFile) {
    if (!/\.test\.(ts|tsx)$/.test(key)) {
      continue;
    }

    for (const specifier of entry.staticImports) {
      const candidates = resolveSpecifier(entry.file, specifier);

      if (!candidates) {
        continue;
      }

      for (const candidate of candidates) {
        const target = toPosix(relative(repo, candidate));

        if (known.has(target)) {
          if (!testImporters.has(target)) {
            testImporters.set(target, new Set());
          }
          testImporters.get(target).add(key);
          break;
        }
      }
    }
  }

  const routeFile = 'frontend/src/routes/routes.tsx';
  const routeImports = new Set();

  const routeEntry = byFile.get(routeFile);

  if (routeEntry) {
    for (const specifier of [...routeEntry.staticImports, ...routeEntry.dynamicImports]) {
      const candidates = resolveSpecifier(routeEntry.file, specifier);

      if (!candidates) {
        continue;
      }

      for (const candidate of candidates) {
        const key = toPosix(relative(repo, candidate));

        if (known.has(key)) {
          routeImports.add(key);
          break;
        }
      }
    }
  }

  const rows = [];

  for (const key of [...known].sort()) {
    const entry = byFile.get(key);
    const fileType = extname(key).replace('.', '');
    const testFiles = new Set(
      /\.(ts|tsx)$/.test(key)
        ? [
            ...(testImporters.get(key) ?? []),
            ...[...known].filter((candidate) => candidate === key.replace(/\.(ts|tsx)$/, '.test.$1')),
          ]
        : [],
    );

    const publicAssets = new Set(
      [...entry.content.matchAll(/['"](\/(?:products|images|assets|fonts)\/[^'"]+)['"]/g)].map(
        (match) => match[1],
      ),
    );

    const direct = [...(incomingStatic.get(key) ?? [])].sort();
    const dynamic = [...(incomingDynamic.get(key) ?? [])].sort();
    const isE2e = key.startsWith('frontend/e2e/');
    const isTest = /\.test\.(ts|tsx)$/.test(key) || (isE2e && key.endsWith('.spec.ts'));
    const isTestSupport = isE2e && !isTest;
    const isDevOnly = /frontend\/src\/pages\/(DesignSystemPage|DiagnosticsPage)\.tsx$/.test(key);
    const isAmbient = key.endsWith('.d.ts');
    const isCss = fileType === 'css';
    const cssImporters = isCss
      ? [...new Set([...(incomingStatic.get(key) ?? []), ...(incomingDynamic.get(key) ?? [])])].sort()
      : [];

    const unreferenced = direct.length === 0 && dynamic.length === 0 && !isTest && !isTestSupport;

    rows.push([
      key,
      fileType,
      isCss ? '' : collectExports(entry.content),
      direct.join('; '),
      dynamic.join('; '),
      routeImports.has(key) || key === routeFile ? 'YES' : 'NO',
      cssImporters.join('; '),
      [...testFiles].join('; '),
      [...publicAssets].join('; '),
      isTest
        ? 'TEST'
        : isTestSupport
          ? 'TEST_SUPPORT'
          : isDevOnly
            ? 'DEV_ONLY'
            : isAmbient
              ? 'TYPE_DECLARATION'
              : unreferenced
                ? 'UNREFERENCED'
                : 'ACTIVE',
      isTest || isTestSupport || isDevOnly || isAmbient || !unreferenced ? 'KEEP' : 'REVIEW',
    ]);
  }

  const header = [
    'file_path',
    'file_type',
    'exports',
    'direct_importers',
    'dynamic_importers',
    'route_entry',
    'css_importers',
    'test_files',
    'public_asset_references',
    'status',
    'deletion_verdict',
  ];

  await writeFile(resolve(evidence, 'frontend-files.csv'), csv(header, rows), 'utf8');
  return rows.length;
}

async function walkBackend(directory, files = []) {
  let entries;

  try {
    entries = await readdir(directory, { withFileTypes: true });
  } catch {
    return files;
  }

  for (const entry of entries) {
    const full = join(directory, entry.name);

    if (entry.isDirectory()) {
      if (entry.name !== 'bin' && entry.name !== 'obj') {
        await walkBackend(full, files);
      }
    } else if (entry.name.endsWith('.cs')) {
      files.push(full);
    }
  }

  return files;
}

function normaliseRoute(route) {
  return route
    .replace(/:guid/g, '')
    .replace(/:int/g, '')
    .replace(/\{[^}]+\}/g, '{}');
}

function controllerEndpoints(content, controllerFile) {
  const controller = /class\s+([A-Za-z0-9_]+)\s*\(/.exec(content)?.[1]
    ?? /class\s+([A-Za-z0-9_]+)/.exec(content)?.[1]
    ?? controllerFile;

  const base = /\[Route\("([^"]+)"\)\]/.exec(content)?.[1] ?? '';

  const endpoints = [];
  const pattern = /\[Http(Get|Post|Put|Patch|Delete)(?:\("([^"]*)"\))?\][\s\S]*?public\s+(?:async\s+)?[^\n(]*?\s([A-Za-z0-9_]+)\s*\(/g;

  for (const match of content.matchAll(pattern)) {
    const method = match[1].toUpperCase();
    const template = match[2] ?? '';
    const action = match[3];
    const route = normaliseRoute(
      [base, template].filter(Boolean).join('/').replace(/\/+/g, '/').replace(/\/$/, ''),
    );

    endpoints.push({ method, route, action, controller });
  }

  return endpoints;
}

function testMethods(content) {
  const methods = [];
  const pattern = /\[(?:Fact|Theory)\][\s\S]*?public\s+(?:async\s+)?(?:Task|void)\s+([A-Za-z0-9_]+)\s*\(/g;

  for (const match of content.matchAll(pattern)) {
    methods.push({ name: match[1], index: match.index ?? 0 });
  }

  return methods;
}

async function regenerateBackend() {
  const controllers = (await walkBackend(resolve(repo, 'backend/src')))
    .filter((file) => file.endsWith('Controller.cs'));
  const tests = (await walkBackend(resolve(repo, 'backend/tests')))
    .filter((file) => file.endsWith('.cs'));

  const testEntries = [];

  for (const file of tests) {
    const content = await readFile(file, 'utf8');
    const literals = [...content.matchAll(/['"](\/api\/v1\/[^'"]*)['"]/g)].map((match) =>
      match[1].replace(/^\//, ''),
    );
    testEntries.push({ file, content, literals, methods: testMethods(content) });
  }

  const rows = [];

  for (const file of controllers.sort()) {
    const content = await readFile(file, 'utf8');
    const controllerName = toPosix(relative(repo, file));

    for (const endpoint of controllerEndpoints(content, controllerName)) {
      // Match the stable namespace before the first route parameter. Tests interpolate real ids, so
      // the literal they contain is usually the namespace itself or a string that starts with it.
      const namespace = endpoint.route.split('{')[0].replace(/\/+$/, '');
      let match = null;

      if (namespace.length > 'api/v1'.length) {
        for (const entry of testEntries) {
          const literal = entry.literals.find(
            (candidate) =>
              candidate === namespace ||
              candidate.startsWith(`${namespace}/`) ||
              candidate.startsWith(`${namespace}?`),
          );

          if (!literal) {
            continue;
          }

          const position = entry.content.indexOf(`/${literal}`);
          const method = [...entry.methods]
            .sort((left, right) => left.index - right.index)
            .filter((candidate) => candidate.index <= position)
            .pop();

          match = {
            file: toPosix(relative(repo, entry.file)),
            method: method?.name ?? 'FILE_LEVEL',
          };
          break;
        }
      }

      rows.push([
        endpoint.method,
        endpoint.route,
        `${endpoint.controller}.${endpoint.action}`,
        match?.file ?? '',
        match?.method ?? 'NOT_VERIFIED',
        match ? 'ROUTE_REFERENCED' : 'NOT_VERIFIED',
        'NOT_VERIFIED',
        'NOT_VERIFIED',
        'NOT_VERIFIED',
        'NOT_VERIFIED',
        'NOT_VERIFIED',
        match ? 'ROUTE_REFERENCED' : 'UNTESTED',
      ]);
    }
  }

  // Some endpoints are exercised through their service rather than over HTTP. Record that honestly
  // as SERVICE_REFERENCED instead of calling the endpoint untested.
  for (const row of rows) {
    if (row[11] !== 'UNTESTED') {
      continue;
    }

    const action = row[2].split('.')[1];
    const pattern = new RegExp(`\\b${action}(?:Async)?\\s*\\(`);
    const owner = testEntries.find((entry) => pattern.test(entry.content));

    if (owner) {
      row[3] = toPosix(relative(repo, owner.file));
      row[4] = 'FILE_LEVEL';
      row[5] = 'SERVICE_REFERENCED';
      row[11] = 'SERVICE_REFERENCED';
    }
  }

  const header = [
    'http_method',
    'endpoint',
    'controller_action',
    'direct_test_file',
    'direct_test_method',
    'positive_case',
    'authentication_failure',
    'authorization_failure',
    'validation_failure',
    'ownership_boundary',
    'error_case',
    'status',
  ];

  await writeFile(resolve(evidence, 'backend-test-coverage.csv'), csv(header, rows), 'utf8');
  return rows.length;
}

const frontendRows = await regenerateFrontend();
const backendRows = await regenerateBackend();

console.log(`frontend-files.csv: ${frontendRows} rows`);
console.log(`backend-test-coverage.csv: ${backendRows} rows`);
