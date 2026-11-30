import { apiRequest } from '../../lib/api/client';
import type { SystemHealth, SystemReadiness } from '../../lib/api/contracts';

export function getSystemHealth(signal?: AbortSignal): Promise<SystemHealth> {
  return apiRequest<SystemHealth>('/api/v1/system/health', { signal });
}

export function getSystemReadiness(signal?: AbortSignal): Promise<SystemReadiness> {
  // 503 is a valid state document in the foundation: the API is live but persistence
  // is not configured yet. Real transport failures still become ApiError.
  return apiRequest<SystemReadiness>('/api/v1/system/readiness', {
    signal,
    acceptedStatuses: [503],
  });
}
