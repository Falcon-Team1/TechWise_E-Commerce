import type { ProblemDetails } from './contracts';

export type ApiErrorKind = 'network' | 'timeout' | 'aborted' | 'http' | 'parse' | 'configuration';

export interface ApiErrorInit {
  kind: ApiErrorKind;
  message: string;
  status?: number;
  code?: string;
  title?: string;
  detail?: string;
  traceId?: string;
  requestId?: string;
  fieldErrors?: Record<string, string[]>;
  cause?: unknown;
}

/**
 * Normalised failure type for every API call. Components never need to know
 * whether a failure came from fetch, a timeout, or an RFC 7807 response.
 */
export class ApiError extends Error {
  readonly kind: ApiErrorKind;
  readonly status?: number;
  readonly code?: string;
  readonly title?: string;
  readonly detail?: string;
  readonly traceId?: string;
  readonly requestId?: string;
  readonly fieldErrors?: Record<string, string[]>;

  constructor(init: ApiErrorInit) {
    super(init.message, init.cause === undefined ? undefined : { cause: init.cause });
    this.name = 'ApiError';
    this.kind = init.kind;
    this.status = init.status;
    this.code = init.code;
    this.title = init.title;
    this.detail = init.detail;
    this.traceId = init.traceId;
    this.requestId = init.requestId;
    this.fieldErrors = init.fieldErrors;
  }

  get isRetryable(): boolean {
    return (
      this.kind === 'network' ||
      this.kind === 'timeout' ||
      this.status === 408 ||
      this.status === 429 ||
      (this.status !== undefined && this.status >= 500)
    );
  }

  get userMessage(): string {
    switch (this.kind) {
      case 'network':
        return 'The TechWise API could not be reached. Check that the backend is running and that the API origin is configured correctly.';
      case 'timeout':
        return 'The TechWise API took too long to respond. Please try again.';
      case 'aborted':
        return 'The request was cancelled.';
      case 'parse':
        return 'The TechWise API returned a response that could not be read.';
      case 'configuration':
        return 'The frontend API configuration is invalid. See the diagnostics page.';
      case 'http':
        if (this.status === 404) {
          return 'The requested resource was not found.';
        }
        if (this.status === 503) {
          return 'The service is not ready yet. This is expected while a required platform decision is pending.';
        }
        return this.detail || this.title || `The request failed with status ${this.status ?? 'unknown'}.`;
      default:
        return 'An unexpected error occurred.';
    }
  }
}

export function isApiError(value: unknown): value is ApiError {
  return value instanceof ApiError;
}

export function toApiError(value: unknown, requestId?: string): ApiError {
  if (isApiError(value)) {
    return value;
  }

  return new ApiError({
    kind: 'network',
    message: value instanceof Error ? value.message : 'Unknown network failure.',
    requestId,
    cause: value,
  });
}

export function problemToApiError(
  problem: ProblemDetails,
  status: number,
  requestId: string | undefined,
): ApiError {
  return new ApiError({
    kind: 'http',
    status,
    code: problem.code,
    title: problem.title,
    detail: problem.detail,
    traceId: problem.traceId,
    requestId,
    fieldErrors: problem.errors,
    message:
      problem.detail ||
      problem.title ||
      `The request failed with status ${status}.`,
  });
}
