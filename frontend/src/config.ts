const parsedInterval = Number(import.meta.env.VITE_POLL_INTERVAL_MS);

/** How often the browser re-reads the backend. This is NOT how often sensors update. */
export const POLL_INTERVAL_MS =
  Number.isFinite(parsedInterval) && parsedInterval >= 1000 ? parsedInterval : 5000;

/** Settings data changes rarely; a slower refresh is enough. */
export const SETTINGS_REFRESH_MS = 15000;

/** A sync is "stale" when older than this many backend sync intervals (minimum 30 s). */
export const STALE_AFTER_SYNC_INTERVALS = 3;
export const STALE_MIN_SECONDS = 30;
