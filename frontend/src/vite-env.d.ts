/// <reference types="vite/client" />

interface ImportMetaEnv {
  /** Absolute http(s) origin of the TechWise API; empty means same-origin /api requests. */
  readonly VITE_API_BASE_URL?: string;
  /** "true" / "false". Opt-in only; defaults to off. */
  readonly VITE_SHOW_ENV_BANNER?: string;
}

interface ImportMeta {
  readonly env: ImportMetaEnv;
}
