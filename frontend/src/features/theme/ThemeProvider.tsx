import {
  createContext,
  useCallback,
  useContext,
  useEffect,
  useMemo,
  useRef,
  useState,
  type ReactNode,
} from 'react';
import { getUserPreferences, updateUserPreferences } from '../../lib/api/techwise';
import { useSession } from '../../hooks/useSession';

export type ThemeMode = 'system' | 'light' | 'dark';
export type ResolvedTheme = 'light' | 'dark';

const STORAGE_KEY = 'techwise.theme';
const MODES: ThemeMode[] = ['system', 'light', 'dark'];

interface ThemeContextValue {
  mode: ThemeMode;
  resolved: ResolvedTheme;
  setMode: (mode: ThemeMode) => void;
}

const ThemeContext = createContext<ThemeContextValue | null>(null);

function isMode(value: unknown): value is ThemeMode {
  return typeof value === 'string' && (MODES as string[]).includes(value);
}

function readStoredMode(): ThemeMode | null {
  try {
    const value = window.localStorage.getItem(STORAGE_KEY);
    return isMode(value) ? value : null;
  } catch {
    return null;
  }
}

function systemTheme(): ResolvedTheme {
  return typeof window.matchMedia === 'function'
    && window.matchMedia('(prefers-color-scheme: dark)').matches
    ? 'dark'
    : 'light';
}

function applyTheme(theme: ResolvedTheme) {
  const root = document.documentElement;
  root.dataset.theme = theme;
  root.style.colorScheme = theme;
  const meta = document.querySelector('meta[name="theme-color"]');
  if (meta) {
    meta.setAttribute('content', theme === 'dark' ? '#0b0b0c' : '#f7f7f8');
  }
}

/**
 * Resolves `system`, `light` and `dark` into a concrete theme, keeps it on <html>, and persists the
 * shopper's choice locally. index.html applies the stored value before first paint, so a dark-mode
 * shopper never sees a white flash on refresh.
 *
 * Signed-in shoppers also carry their choice in the account preferences document; the local value
 * stays authoritative for anonymous visitors and for the pre-paint script.
 */
export function ThemeProvider({ children }: { children: ReactNode }) {
  const { session } = useSession();
  const [mode, setModeState] = useState<ThemeMode>(() => readStoredMode() ?? 'system');
  const [system, setSystem] = useState<ResolvedTheme>(() => systemTheme());
  const syncedUser = useRef<string | null>(null);

  const resolved: ResolvedTheme = mode === 'system' ? system : mode;

  useEffect(() => {
    applyTheme(resolved);
  }, [resolved]);

  useEffect(() => {
    if (typeof window.matchMedia !== 'function') {
      return;
    }

    const media = window.matchMedia('(prefers-color-scheme: dark)');
    const onChange = (event: MediaQueryListEvent) => setSystem(event.matches ? 'dark' : 'light');
    media.addEventListener('change', onChange);
    return () => media.removeEventListener('change', onChange);
  }, []);

  // Adopt the server preference only when this browser has no explicit local choice yet.
  useEffect(() => {
    if (!session || readStoredMode() !== null || syncedUser.current === session.user.userId) {
      return;
    }

    syncedUser.current = session.user.userId;
    let active = true;

    void getUserPreferences()
      .then((preferences) => {
        if (active && isMode(preferences.theme) && preferences.theme !== 'system') {
          setModeState(preferences.theme);
          try {
            window.localStorage.setItem(STORAGE_KEY, preferences.theme);
          } catch {
            // Storage can be unavailable in private mode; the in-memory mode still applies.
          }
        }
      })
      .catch(() => undefined);

    return () => {
      active = false;
    };
  }, [session]);

  const setMode = useCallback(
    (next: ThemeMode) => {
      setModeState(next);

      try {
        window.localStorage.setItem(STORAGE_KEY, next);
      } catch {
        // Ignore storage failures; the current session still reflects the choice.
      }

      if (session) {
        void updateUserPreferences({ theme: next }).catch(() => undefined);
      }
    },
    [session],
  );

  const value = useMemo<ThemeContextValue>(() => ({ mode, resolved, setMode }), [mode, resolved, setMode]);

  return <ThemeContext.Provider value={value}>{children}</ThemeContext.Provider>;
}

export function useTheme(): ThemeContextValue {
  const value = useContext(ThemeContext);
  if (!value) {
    throw new Error('useTheme must be used inside ThemeProvider.');
  }
  return value;
}
