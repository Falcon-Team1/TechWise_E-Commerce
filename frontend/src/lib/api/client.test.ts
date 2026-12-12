import { afterEach, describe, expect, it, vi } from 'vitest';
import { clearSession, getSession, saveSession } from '../auth/session';
import { apiRequest } from './client';

function jsonResponse(body: unknown, status = 200) {
  return new Response(JSON.stringify(body), {
    status,
    headers: { 'Content-Type': 'application/json' },
  });
}

function unauthorized() {
  return new Response(
    JSON.stringify({
      type: 'https://techwise.example/problems/unauthorized',
      title: 'Authentication is required.',
      status: 401,
      code: 'unauthorized',
    }),
    { status: 401, headers: { 'Content-Type': 'application/problem+json' } },
  );
}

const user = {
  userId: '11111111-1111-1111-1111-111111111111',
  email: 'phase7@techwise.test',
  displayName: 'Phase Seven',
  roles: ['Customer'],
};

afterEach(() => {
  vi.unstubAllGlobals();
  clearSession();
});

describe('apiRequest session refresh', () => {
  it('rotates an expired access token once and retries the original request', async () => {
    saveSession({
      accessToken: 'expired-token',
      expiresAtUtc: new Date(Date.now() - 60_000).toISOString(),
      refreshToken: 'refresh-one',
      refreshTokenExpiresAtUtc: new Date(Date.now() + 86_400_000).toISOString(),
      user,
    });

    const calls: string[] = [];

    vi.stubGlobal(
      'fetch',
      vi.fn(async (input: RequestInfo | URL, init?: RequestInit) => {
        const url = String(input);
        calls.push(url);

        if (url.endsWith('/api/v1/auth/refresh')) {
          const body = JSON.parse(String(init?.body)) as { refreshToken: string };
          expect(body.refreshToken).toBe('refresh-one');

          return jsonResponse({
            accessToken: 'fresh-token',
            tokenType: 'Bearer',
            expiresAtUtc: new Date(Date.now() + 15 * 60_000).toISOString(),
            refreshToken: 'refresh-two',
            refreshTokenExpiresAtUtc: new Date(Date.now() + 86_400_000).toISOString(),
            user,
          });
        }

        if (url.endsWith('/api/v1/account/example')) {
          const authorization = new Headers(init?.headers).get('Authorization');
          return authorization === 'Bearer fresh-token'
            ? jsonResponse({ ok: true })
            : unauthorized();
        }

        throw new Error(`Unexpected request: ${url}`);
      }),
    );

    const result = await apiRequest<{ ok: boolean }>('/api/v1/account/example', {
      headers: { Authorization: 'Bearer expired-token' },
    });

    expect(result.ok).toBe(true);
    expect(calls.filter((url) => url.includes('/auth/refresh')).length).toBe(1);
    expect(calls.filter((url) => url.endsWith('/api/v1/account/example')).length).toBe(2);
    expect(getSession()?.accessToken).toBe('fresh-token');
    expect(getSession()?.refreshToken).toBe('refresh-two');
  });

  it('clears the stored session when the refresh token is rejected', async () => {
    saveSession({
      accessToken: 'expired-token',
      expiresAtUtc: new Date(Date.now() - 60_000).toISOString(),
      refreshToken: 'replayed-token',
      refreshTokenExpiresAtUtc: new Date(Date.now() + 86_400_000).toISOString(),
      user,
    });

    vi.stubGlobal(
      'fetch',
      vi.fn(async (input: RequestInfo | URL) => {
        const url = String(input);

        if (url.endsWith('/api/v1/auth/refresh')) {
          return unauthorized();
        }

        if (url.endsWith('/api/v1/account/example')) {
          return unauthorized();
        }

        throw new Error(`Unexpected request: ${url}`);
      }),
    );

    await expect(
      apiRequest('/api/v1/account/example', {
        headers: { Authorization: 'Bearer expired-token' },
      }),
    ).rejects.toMatchObject({ status: 401 });

    expect(getSession()).toBeNull();
  });
});
