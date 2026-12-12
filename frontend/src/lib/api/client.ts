import { apiUrl } from '../../config/env';
import {
  clearSession,
  getAccessToken,
  getSession,
  saveSession,
  type StoredSession,
} from '../auth/session';
import type { ProblemDetails } from './contracts';
import { ApiError, problemToApiError, toApiError } from './errors';

export interface ApiRequestOptions extends Omit<RequestInit, 'signal' | 'body'> {
  json?: unknown;
  body?: BodyInit | null;
  timeoutMs?: number;
  signal?: AbortSignal;
  acceptedStatuses?: number[];
}

const DEFAULT_TIMEOUT_MS = 60_000;
const CORRELATION_HEADER = 'X-Correlation-Id';
const CACHE_TTL_MS = 300_000;

interface CacheEntry {
  expiresAt: number;
  data: unknown;
}

const responseCache = new Map<string, CacheEntry>();

function buildCacheKey(method: string, path: string, json: unknown, headers?: HeadersInit): string {
  const authHeader = new Headers(headers).get('Authorization') ?? '';
  return `${method}:${path}:${authHeader}:${json === undefined ? '' : JSON.stringify(json)}`;
}

function createRequestId(): string {
  if (typeof crypto !== 'undefined' && typeof crypto.randomUUID === 'function') {
    return crypto.randomUUID();
  }

  return `req-${Date.now().toString(36)}-${Math.random().toString(36).slice(2, 10)}`;
}

let refreshInFlight: Promise<boolean> | null = null;

/**
 * Rotates the access token once per expiry. Concurrent requests share one refresh call so a page
 * that fires several requests after the token expires does not burn a chain of refresh tokens.
 * Only a rejected refresh clears the stored session; a network failure leaves it alone.
 */
async function refreshSessionTokens(): Promise<boolean> {
  if (refreshInFlight) {
    return refreshInFlight;
  }

  const current = getSession();

  if (!current?.refreshToken) {
    return false;
  }

  refreshInFlight = (async () => {
    try {
      const response = await fetch(apiUrl('/api/v1/auth/refresh'), {
        method: 'POST',
        headers: {
          Accept: 'application/json, application/problem+json',
          'Content-Type': 'application/json',
        },
        body: JSON.stringify({ refreshToken: current.refreshToken }),
      });

      if (!response.ok) {
        if (response.status === 400 || response.status === 401) {
          clearSession();
        }

        return false;
      }

      const payload = (await response.json()) as Partial<StoredSession>;

      if (
        typeof payload.accessToken !== 'string'
        || typeof payload.expiresAtUtc !== 'string'
        || typeof payload.user !== 'object'
        || payload.user === null
      ) {
        clearSession();
        return false;
      }

      saveSession({
        accessToken: payload.accessToken,
        expiresAtUtc: payload.expiresAtUtc,
        refreshToken: payload.refreshToken,
        refreshTokenExpiresAtUtc: payload.refreshTokenExpiresAtUtc,
        user: payload.user,
      });

      return true;
    } catch {
      return false;
    } finally {
      refreshInFlight = null;
    }
  })();

  return refreshInFlight;
}

function withCurrentAccessToken(headers: Headers): Headers {
  const next = new Headers(headers);
  const token = getAccessToken();

  if (token) {
    next.set('Authorization', `Bearer ${token}`);
  }

  return next;
}

function isAuthEndpoint(path: string): boolean {
  return path.startsWith('/api/v1/auth/');
}

async function readProblem(response: Response): Promise<ProblemDetails | null> {
  const text = await response.text();

  if (!text) {
    return null;
  }

  try {
    const parsed: unknown = JSON.parse(text);
    return typeof parsed === 'object' && parsed !== null ? (parsed as ProblemDetails) : null;
  } catch {
    return null;
  }
}

export async function apiRequest<T>(path: string, options: ApiRequestOptions = {}): Promise<T> {
  const {
    timeoutMs = DEFAULT_TIMEOUT_MS,
    signal,
    json,
    body,
    headers,
    acceptedStatuses = [],
    ...rest
  } = options;

  const method = (rest.method ?? 'GET').toUpperCase();
  const cacheKey = buildCacheKey(method, path, json, headers);

  if (method === 'GET') {
    const cached = responseCache.get(cacheKey);
    if (cached && cached.expiresAt > Date.now()) {
      return cached.data as T;
    }
    if (cached) {
      responseCache.delete(cacheKey);
    }
  }

  const controller = new AbortController();
  let timedOut = false;
  let timeoutId: ReturnType<typeof setTimeout> | undefined;

  const abortFromCaller = () => controller.abort();

  if (signal) {
    if (signal.aborted) {
      controller.abort();
    } else {
      signal.addEventListener('abort', abortFromCaller, { once: true });
    }
  }

  if (timeoutMs > 0) {
    timeoutId = setTimeout(() => {
      timedOut = true;
      controller.abort();
    }, timeoutMs);
  }

  const requestId = createRequestId();
  const requestHeaders = new Headers(headers);
  requestHeaders.set('Accept', 'application/json, application/problem+json');
  requestHeaders.set(CORRELATION_HEADER, requestId);

  let requestBody = body;

  if (json !== undefined) {
    requestHeaders.set('Content-Type', 'application/json');
    requestBody = JSON.stringify(json);
  }

  try {
    const send = (headersToSend: Headers) =>
      fetch(apiUrl(path), {
        ...rest,
        headers: headersToSend,
        body: requestBody,
        signal: controller.signal,
      });

    let response = await send(requestHeaders);

    // A short-lived access token is refreshed once, then the same request is retried. Auth
    // endpoints are excluded so a failed sign-in never loops through the refresh path.
    if (response.status === 401 && !isAuthEndpoint(path) && await refreshSessionTokens()) {
      response = await send(withCurrentAccessToken(requestHeaders));
    }

    const responseRequestId = response.headers.get(CORRELATION_HEADER) ?? requestId;

    if (!response.ok && !acceptedStatuses.includes(response.status)) {
      const problem = await readProblem(response);

      if (problem) {
        throw problemToApiError(problem, response.status, responseRequestId);
      }

      throw new ApiError({
        kind: 'http',
        status: response.status,
        message: response.statusText || `The request failed with status ${response.status}.`,
        requestId: responseRequestId,
      });
    }

    if (response.status === 204 || response.status === 205) {
      return undefined as T;
    }

    const text = await response.text();

    if (!text) {
      return undefined as T;
    }

    const contentType = response.headers.get('Content-Type') ?? '';

    if (contentType.includes('json')) {
      try {
        const parsed = JSON.parse(text) as T;
        if (method === 'GET') {
          responseCache.set(cacheKey, {
            expiresAt: Date.now() + CACHE_TTL_MS,
            data: parsed,
          });
        }
        return parsed;
      } catch (error) {
        throw new ApiError({
          kind: 'parse',
          status: response.status,
          message: 'The API returned malformed JSON.',
          requestId: responseRequestId,
          cause: error,
        });
      }
    }

    if (method === 'GET') {
      responseCache.set(cacheKey, {
        expiresAt: Date.now() + CACHE_TTL_MS,
        data: text,
      });
    }

    return text as T;
  } catch (error) {
    if (error instanceof ApiError) {
      throw error;
    }

    if (controller.signal.aborted) {
      throw new ApiError({
        kind: timedOut ? 'timeout' : 'aborted',
        message: timedOut
          ? `The request timed out after ${timeoutMs} ms.`
          : 'The request was cancelled.',
        requestId,
        cause: error,
      });
    }

    throw toApiError(error, requestId);
  } finally {
    if (timeoutId !== undefined) {
      clearTimeout(timeoutId);
    }

    signal?.removeEventListener('abort', abortFromCaller);
  }
}