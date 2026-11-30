import { describe, expect, it } from 'vitest';
import { resolveEnvironment } from './env';

describe('resolveEnvironment', () => {
  it('uses the same origin by default so production bundles carry no local host', () => {
    const result = resolveEnvironment({ MODE: 'development' });

    expect(result.configurationError).toBeNull();
    expect(result.env.apiBaseUrl).toBe('');
    expect(result.env.showEnvBanner).toBe(false);
    expect(result.env.isDevelopment).toBe(true);
  });

  it('normalises a trailing slash and preserves a base path', () => {
    const result = resolveEnvironment({
      MODE: 'production',
      VITE_API_BASE_URL: 'https://api.techwise.example/base/',
    });

    expect(result.configurationError).toBeNull();
    expect(result.env.apiBaseUrl).toBe('https://api.techwise.example/base');
    expect(result.env.showEnvBanner).toBe(false);
  });

  it('honours an explicit banner override', () => {
    expect(
      resolveEnvironment({ MODE: 'production', VITE_SHOW_ENV_BANNER: 'true' }).env.showEnvBanner,
    ).toBe(true);
    expect(
      resolveEnvironment({ MODE: 'development', VITE_SHOW_ENV_BANNER: 'false' }).env.showEnvBanner,
    ).toBe(false);
  });

  it('rejects a non-http protocol and falls back safely', () => {
    const result = resolveEnvironment({ VITE_API_BASE_URL: 'ftp://api.example.com' });

    expect(result.configurationError).toContain('http or https');
    expect(result.env.apiBaseUrl).toBe('');
  });

  it('rejects credentials and query strings in the API origin', () => {
    expect(
      resolveEnvironment({ VITE_API_BASE_URL: 'https://user:secret@api.example.com' })
        .configurationError,
    ).toContain('credentials');

    expect(
      resolveEnvironment({ VITE_API_BASE_URL: 'https://api.example.com?token=secret' })
        .configurationError,
    ).toContain('query string');
  });

  it('rejects a relative URL', () => {
    const result = resolveEnvironment({ VITE_API_BASE_URL: '/api' });

    expect(result.configurationError).toContain('absolute');
    expect(result.env.apiBaseUrl).toBe('');
  });
});
