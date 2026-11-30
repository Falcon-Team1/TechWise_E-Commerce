/**
 * Environment configuration.
 *
 * Every VITE_* value is embedded in the browser bundle, so this module only
 * accepts non-secret configuration. The API origin is never hard-coded at a
 * call site: all requests go through `apiUrl()`.
 */

export interface AppEnvironment {
  /** Normalised API origin without a trailing slash; empty means same-origin /api requests. */
  readonly apiBaseUrl: string;
  /** Whether the development strip is rendered in the shell. */
  readonly showEnvBanner: boolean;
  /** Vite mode: development, production, test. */
  readonly mode: string;
  readonly isDevelopment: boolean;
}

export interface EnvironmentResolution {
  readonly env: AppEnvironment;
  /** Non-null when a supplied value was invalid and the safe default was used. */
  readonly configurationError: string | null;
}

/** Production-safe default: the API is served by the same origin unless configured otherwise. */
const SAME_ORIGIN_API_BASE_URL = '';

function readBoolean(raw: string | undefined, fallback: boolean): boolean {
  if (raw === undefined || raw.trim() === '') {
    return fallback;
  }

  const value = raw.trim().toLowerCase();

  if (value === 'true' || value === '1') {
    return true;
  }

  if (value === 'false' || value === '0') {
    return false;
  }

  return fallback;
}

/**
 * Accepts only absolute http(s) origins. Credentials, query strings and
 * fragments are rejected so the value cannot smuggle secrets into the bundle.
 */
function normaliseApiBaseUrl(raw: string | undefined): string {
  const candidate = raw?.trim() ?? '';

  if (!candidate) {
    return SAME_ORIGIN_API_BASE_URL;
  }

  let parsed: URL;

  try {
    parsed = new URL(candidate);
  } catch {
    throw new Error(
      `VITE_API_BASE_URL must be an absolute http(s) URL. Received "${candidate}".`,
    );
  }

  if (parsed.protocol !== 'http:' && parsed.protocol !== 'https:') {
    throw new Error('VITE_API_BASE_URL must use http or https.');
  }

  if (parsed.username || parsed.password) {
    throw new Error('VITE_API_BASE_URL must not contain credentials.');
  }

  if (parsed.search || parsed.hash) {
    throw new Error('VITE_API_BASE_URL must not contain a query string or fragment.');
  }

  const path = parsed.pathname.replace(/\/+$/, '');

  return `${parsed.origin}${path}`;
}

/**
 * Pure resolver so the contract can be tested without touching import.meta.
 */
export function resolveEnvironment(
  source: Pick<ImportMetaEnv, 'VITE_API_BASE_URL' | 'VITE_SHOW_ENV_BANNER'> & {
    readonly MODE?: string;
  },
): EnvironmentResolution {
  const mode = source.MODE ?? 'development';
  const isDevelopment = mode !== 'production';
  // Opt-in only: the development strip exposes the API origin, so it must never
  // appear for normal users even when the app runs from a dev server.
  const showEnvBanner = readBoolean(source.VITE_SHOW_ENV_BANNER, false);

  try {
    return {
      env: {
        apiBaseUrl: normaliseApiBaseUrl(source.VITE_API_BASE_URL),
        showEnvBanner,
        mode,
        isDevelopment,
      },
      configurationError: null,
    };
  } catch (error) {
    return {
      env: {
        apiBaseUrl: SAME_ORIGIN_API_BASE_URL,
        showEnvBanner,
        mode,
        isDevelopment,
      },
      configurationError: error instanceof Error ? error.message : 'Invalid environment configuration.',
    };
  }
}

export const environment = resolveEnvironment(import.meta.env);
export const env = environment.env;

/** Joins the configured API origin with a versioned API path. */
export function apiUrl(path: string): string {
  const suffix = path.startsWith('/') ? path : `/${path}`;
  return `${env.apiBaseUrl}${suffix}`;
}
