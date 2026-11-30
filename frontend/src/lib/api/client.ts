import { apiUrl } from '../../config/env';
import type { ProblemDetails } from './contracts';
import { ApiError, problemToApiError, toApiError } from './errors';

export interface ApiRequestOptions extends Omit<RequestInit, 'signal' | 'body'> {
  /** JSON payload; serialised automatically. */
  json?: unknown;
  /** Raw body when the caller needs full control. */
  body?: BodyInit | null;
  /** Per-request timeout. Defaults to 10 seconds. Set to 0 to disable. */
  timeoutMs?: number;
  signal?: AbortSignal;
  /**
   * HTTP statuses whose JSON body is a valid domain payload rather than a
   * failure. Used by readiness, which returns 503 with a state document until
   * UD-01 is resolved.
   */
  acceptedStatuses?: number[];
}

const DEFAULT_TIMEOUT_MS = 10_000;
const CORRELATION_HEADER = 'X-Correlation-Id';

function createRequestId(): string {
  if (typeof crypto !== 'undefined' && typeof crypto.randomUUID === 'function') {
    return crypto.randomUUID();
  }

  return `req-${Date.now().toString(36)}-${Math.random().toString(36).slice(2, 10)}`;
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

/**
 * Typed fetch wrapper for the TechWise API.
 *
 * - Resolves with the direct JSON payload on success (no envelope).
 * - Normalises every failure into `ApiError`, including RFC 7807 problems.
 * - Sends and surfaces `X-Correlation-Id` for support and log correlation.
 * - Never reads a base URL from anywhere except `config/env.ts`.
 */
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
    const response = await fetch(apiUrl(path), {
      ...rest,
      headers: requestHeaders,
      body: requestBody,
      signal: controller.signal,
    });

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
        return JSON.parse(text) as T;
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
