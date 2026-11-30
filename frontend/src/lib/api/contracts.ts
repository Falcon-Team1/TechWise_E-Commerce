/** RFC 7807 problem document as emitted by TechWise.Api. */
export interface ProblemDetails {
  type?: string;
  title?: string;
  status?: number;
  detail?: string;
  instance?: string;
  /** Stable machine-readable error code, e.g. "not_found". */
  code?: string;
  /** Trace identifier safe to show to a user for support. */
  traceId?: string;
  /** Present on validation failures. */
  errors?: Record<string, string[]>;
}

export interface HealthCheck {
  name: string;
  status: string;
  detail?: string | null;
}

export interface SystemHealth {
  status: string;
  service: string;
  version: string;
  environment: string;
  timestampUtc: string;
  uptimeSeconds: number;
  checks: HealthCheck[];
}

export interface SystemReadiness {
  status: string;
  service: string;
  timestampUtc: string;
  checks: HealthCheck[];
}
