import { Bookmark, CircleHelp, Lock, Moon, OctagonX, ShieldHalf, Unplug, type LucideIcon } from 'lucide-react';
import type { Messages } from '@/i18n/messages';
import { fmt } from '@/i18n/messages';
import type { SpecialSpaceBreakdown } from '@/services/types';

export type SpecialKey =
  | 'reserved'
  | 'failed'
  | 'potentiallyFailed'
  | 'closed'
  | 'sleeping'
  | 'buffer'
  | 'offlineOrUnknown';

/** Full class strings per status (Tailwind needs static names). */
export interface StatusTone {
  dot: string;
  text: string;
  soft: string;
  border: string;
}

export const tones = {
  occupied: { dot: 'bg-occupied', text: 'text-occupied-fg', soft: 'bg-occupied-soft', border: 'border-occupied-border' },
  available: { dot: 'bg-available', text: 'text-available-fg', soft: 'bg-available-soft', border: 'border-available-border' },
  reserved: { dot: 'bg-reserved', text: 'text-reserved-fg', soft: 'bg-reserved-soft', border: 'border-reserved-border' },
  failed: { dot: 'bg-failed', text: 'text-failed-fg', soft: 'bg-failed-soft', border: 'border-failed-border' },
  potentiallyFailed: {
    dot: 'bg-potentially-failed',
    text: 'text-potentially-failed-fg',
    soft: 'bg-potentially-failed-soft',
    border: 'border-potentially-failed-border',
  },
  closed: { dot: 'bg-closed', text: 'text-closed-fg', soft: 'bg-closed-soft', border: 'border-closed-border' },
  sleeping: { dot: 'bg-sleeping', text: 'text-sleeping-fg', soft: 'bg-sleeping-soft', border: 'border-sleeping-border' },
  buffer: { dot: 'bg-buffer', text: 'text-buffer-fg', soft: 'bg-buffer-soft', border: 'border-buffer-border' },
  offlineOrUnknown: {
    dot: 'bg-sleeping',
    text: 'text-sleeping-fg',
    soft: 'bg-sleeping-soft',
    border: 'border-sleeping-border',
  },
} satisfies Record<string, StatusTone>;

export interface SpecialStatusItem {
  key: SpecialKey;
  label: string;
  hint: string;
  count: number;
  icon: LucideIcon;
  tone: StatusTone;
  /** Faults that operators should notice immediately. */
  isFault: boolean;
}

/**
 * Special categories, always kept separate from occupied/available.
 * Offline/unknown is derived from controller health (not from inventing a Parksol sensor field).
 */
export function specialStatusItems(
  special: SpecialSpaceBreakdown,
  t: Messages,
  sensorsOfflineOrUnknown = 0,
): SpecialStatusItem[] {
  return [
    {
      key: 'failed',
      label: t.special.failed,
      hint: t.special.failedHint,
      count: special.failedCount,
      icon: OctagonX,
      tone: tones.failed,
      isFault: true,
    },
    {
      key: 'potentiallyFailed',
      label: t.special.potentiallyFailed,
      hint: t.special.potentiallyFailedHint,
      count: special.potentiallyFailedCount,
      icon: CircleHelp,
      tone: tones.potentiallyFailed,
      isFault: true,
    },
    {
      key: 'offlineOrUnknown',
      label: t.special.offlineOrUnknown,
      hint: t.special.offlineOrUnknownHint,
      count: sensorsOfflineOrUnknown,
      icon: Unplug,
      tone: tones.offlineOrUnknown,
      isFault: true,
    },
    {
      key: 'reserved',
      label: t.special.reserved,
      hint: t.special.reservedHint,
      count: special.reservedCount,
      icon: Bookmark,
      tone: tones.reserved,
      isFault: false,
    },
    {
      key: 'closed',
      label: t.special.closed,
      hint: t.special.closedHint,
      count: special.closedCount,
      icon: Lock,
      tone: tones.closed,
      isFault: false,
    },
    {
      key: 'sleeping',
      label: t.special.sleeping,
      hint: t.special.sleepingHint,
      count: special.sleepingCount,
      icon: Moon,
      tone: tones.sleeping,
      isFault: false,
    },
    {
      key: 'buffer',
      label: t.special.buffer,
      hint: fmt(t.special.bufferHint, { free: special.freeBufferSpaces }),
      count: special.totalBufferSpaces,
      icon: ShieldHalf,
      tone: tones.buffer,
      isFault: false,
    },
  ];
}
