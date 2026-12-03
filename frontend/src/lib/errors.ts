import { ApiError } from '@/services/apiClient';
import type { Messages } from '@/i18n/messages';

/** Localized, user-facing text for any error, plus the backend's technical detail if present. */
export function describeError(error: unknown, t: Messages): { message: string; detail: string | null } {
  if (error instanceof ApiError) {
    return { message: t.errors[error.kind], detail: error.detail };
  }
  return { message: t.errors.unknown, detail: null };
}
