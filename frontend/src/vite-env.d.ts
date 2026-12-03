/// <reference types="vite/client" />

interface ImportMetaEnv {
  /** Browser polling interval in ms (non-secret). */
  readonly VITE_POLL_INTERVAL_MS?: string;
  /** Code of the single parking project this dashboard monitors (non-secret). */
  readonly VITE_PARKING_PROJECT_CODE?: string;
}

interface ImportMeta {
  readonly env: ImportMetaEnv;
}
