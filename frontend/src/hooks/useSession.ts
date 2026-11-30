import { useCallback, useSyncExternalStore } from 'react';
import {
  clearSession,
  getSession,
  onSessionChange,
  saveSession,
  type StoredSession,
} from '../lib/auth/session';

interface SessionState {
  session: StoredSession | null;
  signIn: (session: StoredSession) => void;
  signOut: () => void;
}

/** Subscribes the component tree to the stored client session. */
export function useSession(): SessionState {
  const session = useSyncExternalStore(
    onSessionChange,
    getSession,
    () => null,
  );

  const signIn = useCallback((next: StoredSession) => {
    saveSession(next);
  }, []);

  const signOut = useCallback(() => {
    clearSession();
  }, []);

  return { session, signIn, signOut };
}
