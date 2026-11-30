import { afterEach, describe, expect, it, vi } from 'vitest';
import { apiRequest } from './client';

function jsonResponse(body: unknown, status = 200, headers: Record<string, string> = {}) {
  return new Response(JSON.stringify(body), {
    status,
    headers: { 'Content-Type': 'application/json', ...headers },
  });
}

afterEach(() => {
  vi.unstubAllGlobals();
});

describe('apiRequest', () => {
  it('returns the direct JSON payload and sends a correlation id', async () => {
    const fetchMock = vi.fn().mockResolvedValue(
      jsonResponse({ status: 'ok' }, 200, { 'X-Correlation-Id': 'server-correlation-id' }),
    );
    vi.stubGlobal('fetch', fetchMock);

    const result = await apiRequest<{ status: string }>('/api/v1/system/health');

    expect(result).toEqual({ status: 'ok' });
    expect(fetchMock).toHaveBeenCalledTimes(1);

    const [url, init] = fetchMock.mock.calls[0] as [string, RequestInit];
    expect(url).toBe('/api/v1/system/health');
    expect(init.method).toBeUndefined();

    const headers = init.headers as Headers;
    expect(headers.get('Accept')).toContain('application/problem+json');
    expect(headers.get('X-Correlation-Id')).toMatch(/^[A-Za-z0-9._-]{1,128}$/);
  });

  it('normalises an RFC 7807 problem response', async () => {
    const problem = {
      type: 'urn:techwise:problem:not_found',
      title: 'The requested resource was not found.',
      status: 404,
      detail: 'No route matches this path.',
      instance: '/api/v1/does-not-exist',
      code: 'not_found',
      traceId: '00-trace-id',
    };

    const fetchMock = vi.fn().mockResolvedValue(
      new Response(JSON.stringify(problem), {
        status: 404,
        headers: {
          'Content-Type': 'application/problem+json',
          'X-Correlation-Id': 'correlation-404',
        },
      }),
    );
    vi.stubGlobal('fetch', fetchMock);

    await expect(apiRequest('/api/v1/does-not-exist')).rejects.toMatchObject({
      kind: 'http',
      status: 404,
      code: 'not_found',
      title: problem.title,
      traceId: '00-trace-id',
      requestId: 'correlation-404',
    });
  });

  it('turns a fetch failure into a network error', async () => {
    vi.stubGlobal('fetch', vi.fn().mockRejectedValue(new TypeError('Failed to fetch')));

    await expect(apiRequest('/api/v1/system/health')).rejects.toMatchObject({
      kind: 'network',
    });
  });

  it('times out an unresponsive request', async () => {
    const fetchMock = vi.fn().mockImplementation((_url: string, init: RequestInit) => {
      return new Promise((_resolve, reject) => {
        init.signal?.addEventListener('abort', () => {
          reject(new DOMException('Aborted', 'AbortError'));
        });
      });
    });
    vi.stubGlobal('fetch', fetchMock);

    await expect(apiRequest('/slow', { timeoutMs: 10 })).rejects.toMatchObject({
      kind: 'timeout',
    });
  });

  it('supports 204 responses without a body', async () => {
    vi.stubGlobal('fetch', vi.fn().mockResolvedValue(new Response(null, { status: 204 })));

    await expect(apiRequest('/empty')).resolves.toBeUndefined();
  });

  it('reports malformed JSON as a parse error', async () => {
    vi.stubGlobal(
      'fetch',
      vi.fn().mockResolvedValue(
        new Response('{not-json', {
          status: 200,
          headers: { 'Content-Type': 'application/json' },
        }),
      ),
    );

    await expect(apiRequest('/broken')).rejects.toMatchObject({ kind: 'parse' });
  });

  it('serialises a JSON body and sets the content type', async () => {
    const fetchMock = vi.fn().mockResolvedValue(jsonResponse({ ok: true }, 201));
    vi.stubGlobal('fetch', fetchMock);

    await apiRequest('/api/v1/example', { method: 'POST', json: { name: 'TechWise' } });

    const [, init] = fetchMock.mock.calls[0] as [string, RequestInit];
    expect(init.body).toBe(JSON.stringify({ name: 'TechWise' }));
    expect((init.headers as Headers).get('Content-Type')).toBe('application/json');
  });

  it('treats an accepted non-2xx status as a domain payload', async () => {
    const readiness = {
      status: 'not_ready',
      service: 'TechWise.Api',
      timestampUtc: '2026-01-01T00:00:00Z',
      checks: [{ name: 'persistence', status: 'not_configured', detail: 'UD-01 pending' }],
    };
    vi.stubGlobal('fetch', vi.fn().mockResolvedValue(jsonResponse(readiness, 503)));

    const result = await apiRequest<typeof readiness>('/api/v1/system/readiness', {
      acceptedStatuses: [503],
    });

    expect(result.status).toBe('not_ready');
    expect(result.checks[0].name).toBe('persistence');
  });

  it('still rejects a non-2xx status that is not accepted', async () => {
    vi.stubGlobal('fetch', vi.fn().mockResolvedValue(jsonResponse({ status: 'not_ready' }, 503)));

    await expect(apiRequest('/api/v1/system/readiness')).rejects.toMatchObject({
      kind: 'http',
      status: 503,
    });
  });
});
