export function formatNumber(value: number, locale: string): string {
  return new Intl.NumberFormat(locale).format(value);
}

export function formatPercent(value: number, locale: string): string {
  return `${new Intl.NumberFormat(locale, { maximumFractionDigits: 1, minimumFractionDigits: 0 }).format(value)}%`;
}

/**
 * Language-neutral "2026-11-26 16:41:55" in the viewer's local time zone. A fixed numeric
 * format (24 h, Latin digits) keeps the text stable inside right-to-left layouts.
 */
export function formatDateTime(iso: string | null | undefined): string | null {
  if (!iso) return null;
  const d = new Date(iso);
  if (Number.isNaN(d.getTime())) return null;
  const p = (n: number) => String(n).padStart(2, '0');
  return `${d.getFullYear()}-${p(d.getMonth() + 1)}-${p(d.getDate())} ${p(d.getHours())}:${p(d.getMinutes())}:${p(d.getSeconds())}`;
}

/** "12 seconds ago" / "قبل 12 ثانية", using the platform's localization. */
export function formatRelative(fromMs: number, nowMs: number, locale: string): string {
  const seconds = Math.max(0, Math.round((nowMs - fromMs) / 1000));
  const rtf = new Intl.RelativeTimeFormat(locale, { numeric: 'always' });
  if (seconds < 60) return rtf.format(-seconds, 'second');
  const minutes = Math.round(seconds / 60);
  if (minutes < 60) return rtf.format(-minutes, 'minute');
  const hours = Math.round(minutes / 60);
  if (hours < 48) return rtf.format(-hours, 'hour');
  return rtf.format(-Math.round(hours / 24), 'day');
}

/** Safe percentage for bars (0-100). */
export function clampPercent(value: number): number {
  if (!Number.isFinite(value)) return 0;
  return Math.min(100, Math.max(0, value));
}
