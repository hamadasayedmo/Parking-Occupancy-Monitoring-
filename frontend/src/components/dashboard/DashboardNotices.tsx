import { Clock3, Info, TriangleAlert, WifiOff } from 'lucide-react';
import type { ReactNode } from 'react';
import { Button } from '@/components/ui/button';
import { useLanguage } from '@/i18n/LanguageProvider';
import { fmt } from '@/i18n/messages';
import type { ConfirmedOverlap } from '@/lib/dataQuality';
import { formatRelative } from '@/lib/format';
import type { LiveStatus } from '@/lib/liveStatus';
import { cn } from '@/lib/utils';

type Tone = 'danger' | 'warning' | 'info';

const toneClass: Record<Tone, string> = {
  danger: 'border-failed-border bg-failed-soft text-failed-fg',
  warning: 'border-potentially-failed-border bg-potentially-failed-soft text-potentially-failed-fg',
  info: 'border-border bg-card text-muted-foreground',
};

function Notice({ tone, icon: Icon, children }: { tone: Tone; icon: typeof Info; children: ReactNode }) {
  return (
    <div role={tone === 'info' ? 'note' : 'alert'} className={cn('flex gap-2.5 rounded-lg border px-3.5 py-2.5 text-sm', toneClass[tone])}>
      <Icon className="mt-0.5 size-4 shrink-0" aria-hidden />
      <div className="min-w-0 flex-1 text-foreground/85">{children}</div>
    </div>
  );
}

interface Props {
  live: LiveStatus;
  lastSyncError: string | null;
  lastLoadedAt: number | null;
  nowMs: number;
  overlaps: ConfirmedOverlap[];
  laggingCount: number;
  pendingCount: number;
  unmappedCount: number;
  onOpenSettings: () => void;
}

/** Everything that affects how far the figures can be trusted, most severe first. */
export function DashboardNotices({
  live,
  lastSyncError,
  lastLoadedAt,
  nowMs,
  overlaps,
  laggingCount,
  pendingCount,
  unmappedCount,
  onOpenSettings,
}: Props) {
  const { t, locale } = useLanguage();
  const notices: ReactNode[] = [];

  if (live.isStale) {
    notices.push(
      <Notice key="stale" tone="danger" icon={live.state === 'serverUnreachable' ? WifiOff : Clock3}>
        <p className="font-medium">{t.status.staleHint}</p>
        {live.state === 'serverUnreachable' && lastLoadedAt ? (
          <p className="text-xs">{fmt(t.status.serverHint, { when: formatRelative(lastLoadedAt, nowMs, locale) })}</p>
        ) : null}
        {lastSyncError ? (
          <p className="mt-0.5 text-xs text-muted-foreground">
            {t.status.lastError}: <bdi>{lastSyncError}</bdi>
          </p>
        ) : null}
      </Notice>,
    );
  } else if (live.state === 'degraded' && lastSyncError) {
    notices.push(
      <Notice key="degraded" tone="warning" icon={TriangleAlert}>
        {t.status.lastError}: <bdi>{lastSyncError}</bdi>
      </Notice>,
    );
  }

  for (const o of overlaps) {
    notices.push(
      <Notice key={`overlap-${o.firstId}-${o.secondId}`} tone="danger" icon={TriangleAlert}>
        <span className="font-medium">{t.dashboard.noticeOverlapTitle}: </span>
        {fmt(t.dashboard.noticeOverlap, { a: o.firstId, b: o.secondId, n: o.sensorCount })}
      </Notice>,
    );
  }

  if (laggingCount > 0) {
    notices.push(
      <Notice key="lagging" tone="warning" icon={Clock3}>
        {fmt(t.dashboard.noticeLagging, { n: laggingCount })}
      </Notice>,
    );
  }

  if (pendingCount > 0 || unmappedCount > 0) {
    notices.push(
      <Notice key="mapping" tone="info" icon={Info}>
        <div className="flex flex-wrap items-center justify-between gap-2">
          <span>
            {[
              pendingCount > 0 ? fmt(t.dashboard.noticePending, { n: pendingCount }) : null,
              unmappedCount > 0 ? fmt(t.dashboard.noticeUnmapped, { n: unmappedCount }) : null,
            ]
              .filter(Boolean)
              .join(' ')}
          </span>
          <Button size="sm" variant="outline" className="h-7" onClick={onOpenSettings}>
            {t.dashboard.goToSettings}
          </Button>
        </div>
      </Notice>,
    );
  }

  return notices.length > 0 ? <div className="space-y-2">{notices}</div> : null;
}
