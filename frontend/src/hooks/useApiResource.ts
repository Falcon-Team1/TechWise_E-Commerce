import { useCallback, useEffect, useRef, useState } from 'react';
import type { ApiError } from '../lib/api/errors';
import { toApiError } from '../lib/api/errors';

export type ResourceStatus = 'idle' | 'loading' | 'success' | 'error';

export interface UseApiResourceOptions {
  /** When false, no request is made and the resource stays idle. */
  enabled?: boolean;
  /** Change this value to re-run the request (e.g. a search query). */
  key?: string;
}

export interface UseApiResourceResult<T> {
  data: T | null;
  error: ApiError | null;
  status: ResourceStatus;
  /** Initial load with no data yet. */
  isLoading: boolean;
  /** A reload is in flight while previous data is still on screen. */
  isRefreshing: boolean;
  reload: () => Promise<void>;
}

/**
 * Small, dependency-free async resource hook for the foundation.
 *
 * TanStack Query is intentionally deferred: the foundation only needs one
 * honest request lifecycle (loading / success / empty / error / retry).
 */
export function useApiResource<T>(
  fetcher: (signal: AbortSignal) => Promise<T>,
  options: UseApiResourceOptions = {},
): UseApiResourceResult<T> {
  const { enabled = true, key = '' } = options;
  const fetcherRef = useRef(fetcher);
  const requestRef = useRef(0);
  const abortRef = useRef<AbortController | null>(null);

  const [state, setState] = useState<{
    data: T | null;
    error: ApiError | null;
    status: ResourceStatus;
  }>({ data: null, error: null, status: 'idle' });

  // Keep the latest fetcher without making it an effect dependency.
  useEffect(() => {
    fetcherRef.current = fetcher;
  });

  const load = useCallback(async () => {
    const requestId = ++requestRef.current;

    abortRef.current?.abort();
    const controller = new AbortController();
    abortRef.current = controller;

    setState((previous) => ({ ...previous, status: 'loading', error: null }));

    try {
      const data = await fetcherRef.current(controller.signal);

      if (requestRef.current === requestId && !controller.signal.aborted) {
        setState({ data, error: null, status: 'success' });
      }
    } catch (error) {
      if (requestRef.current !== requestId || controller.signal.aborted) {
        return;
      }

      setState((previous) => ({
        ...previous,
        error: toApiError(error),
        status: 'error',
      }));
    }
  }, []);

  useEffect(() => {
    if (!enabled) {
      setState({ data: null, error: null, status: 'idle' });
      return;
    }

    void load();

    return () => {
      requestRef.current += 1;
      abortRef.current?.abort();
    };
  }, [enabled, key, load]);

  return {
    data: state.data,
    error: state.error,
    status: state.status,
    isLoading: state.status === 'loading' && state.data === null,
    isRefreshing: state.status === 'loading' && state.data !== null,
    reload: load,
  };
}
