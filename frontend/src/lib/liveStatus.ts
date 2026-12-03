import { STALE_AFTER_SYNC_INTERVALS, STALE_MIN_SECONDS } from '@/config';
import type { SyncStatusSummary } from '@/services/types';

export type LiveState =
  | 'live' // recent successful sync and connected
  | 'degraded' // recent success, but backend currently reports a connection problem
  | 'stale' // last successful sync is older than the freshness window
  | 'serverUnreachable' // browser cannot reach our backend; showing older data
  | 'neverSynced';

export interface LiveStatus {
  state: LiveState;
  lastSyncMs: number | null;
  ageSeconds: number | null;
  /** True whenever the numbers on screen should be treated with caution. */
  isStale: boolean;
}

/**
 * Freshness is judged from the BACKEND's last successful sync - not from how often the
 * browser polls - because sensors only update when the backend completes a sync.
 */
export function computeLiveStatus(
  sync: SyncStatusSummary | undefined,
  refreshFailed: boolean,
  nowMs: number,
): LiveStatus {
  const lastSyncMs = sync?.lastSuccessfulSyncAtUtc ? Date.parse(sync.lastSuccessfulSyncAtUtc) : null;
  const validLast = lastSyncMs !== null && !Number.isNaN(lastSyncMs) ? lastSyncMs : null;
  const ageSeconds = validLast === null ? null : Math.max(0, (nowMs - validLast) / 1000);

  if (!sync || validLast === null) {
    return {
      state: refreshFailed ? 'serverUnreachable' : 'neverSynced',
      lastSyncMs: null,
      ageSeconds: null,
      isStale: true,
    };
  }

  const threshold = Math.max(sync.syncIntervalSeconds * STALE_AFTER_SYNC_INTERVALS, STALE_MIN_SECONDS);
  const tooOld = (ageSeconds ?? 0) > threshold;

  if (refreshFailed) return { state: 'serverUnreachable', lastSyncMs: validLast, ageSeconds, isStale: true };
  if (tooOld) return { state: 'stale', lastSyncMs: validLast, ageSeconds, isStale: true };
  if (!sync.isConnected) return { state: 'degraded', lastSyncMs: validLast, ageSeconds, isStale: false };
  return { state: 'live', lastSyncMs: validLast, ageSeconds, isStale: false };
}
