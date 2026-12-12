/**
 * Client session storage for the JWT access token.
 *
 * The token is kept in sessionStorage, so it is scoped to the tab and cleared
 * when the tab closes. It is never used to decide authorization: every protected
 * call is authorized by the backend, and the UI only reflects what the backend
 * returned. A production deployment should prefer an httpOnly cookie issued by
 * the backend; that requires a server-side session endpoint and is recorded as
 * remaining work.
 */

export interface StoredSession {
  accessToken: string;
  expiresAtUtc: string;
  /**
   * Rotating refresh credential. It is stored in sessionStorage beside the access token and is
   * revoked by the backend on sign-out or password reset; it is never used to decide authorization.
   */
  refreshToken?: string;
  refreshTokenExpiresAtUtc?: string;
  user: {
    userId: string;
    email: string;
    displayName: string;
    roles: string[];
  };
}

const STORAGE_KEY = 'techwise.session';
const CHANGE_EVENT = 'techwise:session-changed';

// useSyncExternalStore requires a stable snapshot. Parsing storage on every call would return a new
// object each time and cause an infinite render loop once a session exists.
let snapshot: StoredSession | null = null;
let snapshotRaw: string | null | undefined;

function isSession(value: unknown): value is StoredSession {
  if (typeof value !== 'object' || value === null) {
    return false;
  }
  

  const candidate = value as Partial<StoredSession>;
  return typeof candidate.accessToken === 'string'
    && typeof candidate.expiresAtUtc === 'string'
    && typeof candidate.user === 'object'
    && candidate.user !== null;
}


export function getSession(): StoredSession | null {
  if (typeof window === 'undefined') {
    return null;
  }

  
  const raw = window.sessionStorage.getItem(STORAGE_KEY);

  if (raw === snapshotRaw) {
    return snapshot;
  }

  snapshotRaw = raw;

  if (!raw) {
    snapshot = null;
    return null;
  }

  try {
    const parsed: unknown = JSON.parse(raw);

    if (!isSession(parsed)) {
      window.sessionStorage.removeItem(STORAGE_KEY);
      snapshotRaw = null;
      snapshot = null;
      return null;
    }

    if (Date.parse(parsed.expiresAtUtc) <= Date.now()) {
      // The access token is short-lived by design. Keep the session while a refresh credential is
      // still valid so the next API call can rotate it; otherwise the tab must sign in again.
      const refreshValid = typeof parsed.refreshToken === 'string'
        && typeof parsed.refreshTokenExpiresAtUtc === 'string'
        && Date.parse(parsed.refreshTokenExpiresAtUtc) > Date.now();

      if (!refreshValid) {
        window.sessionStorage.removeItem(STORAGE_KEY);
        snapshotRaw = null;
        snapshot = null;
        return null;
      }
    }

    snapshot = parsed;
    return parsed;
  } catch {
    window.sessionStorage.removeItem(STORAGE_KEY);
    snapshotRaw = null;
    snapshot = null;
    return null;
  }
}

export function getAccessToken(): string | null {
  return getSession()?.accessToken ?? null;
}

export function getRefreshToken(): string | null {
  return getSession()?.refreshToken ?? null;
}

export function saveSession(session: StoredSession): void {
  if (typeof window === 'undefined') {
    return;
  }

  const serialised = JSON.stringify(session);
  window.sessionStorage.setItem(STORAGE_KEY, serialised);
  snapshotRaw = serialised;
  snapshot = session;
  window.dispatchEvent(new Event(CHANGE_EVENT));
}

export function clearSession(): void {
  if (typeof window === 'undefined') {
    return;
  }

  window.sessionStorage.removeItem(STORAGE_KEY);
  snapshotRaw = null;
  snapshot = null;
  window.dispatchEvent(new Event(CHANGE_EVENT));
}

export function onSessionChange(listener: () => void): () => void {
  if (typeof window === 'undefined') {
    return () => undefined;
  }

  window.addEventListener(CHANGE_EVENT, listener);
  window.addEventListener('storage', listener);

  return () => {
    window.removeEventListener(CHANGE_EVENT, listener);
    window.removeEventListener('storage', listener);
  };
}
