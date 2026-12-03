import { RefreshCw } from 'lucide-react';
import { Button } from '@/components/ui/button';
import { Num } from '@/components/common/Num';
import { Pill } from '@/components/common/Pill';
import { useLanguage } from '@/i18n/LanguageProvider';
import { formatDateTime, formatRelative } from '@/lib/format';
import type { LiveStatus } from '@/lib/liveStatus';
import { tones } from '@/lib/statusStyles';
import { cn } from '@/lib/utils';
import type { SyncStatusSummary } from '@/services/types';

interface Props {
  projectName: string;
  location: string | null;
  sync: SyncStatusSummary;
  live: LiveStatus;
  nowMs: number;
  isMock: boolean;
  isFetching: boolean;
  onRefresh: () => void;
}

export function DashboardHeader({
  projectName,
  sync,
  live,
  nowMs,
  isMock,
  isFetching,
  onRefresh,
}: Props) {
  const { t, locale } = useLanguage();
  const lastSyncAbs = formatDateTime(sync.lastSuccessfulSyncAtUtc);
  const lastSyncRel = live.lastSyncMs !== null ? formatRelative(live.lastSyncMs, nowMs, locale) : null;

  return (
    <header className="flex items-start justify-between gap-3">
      <div className="min-w-0">
        <h1 className="text-2xl font-semibold tracking-tight">
          <bdi>{projectName}</bdi>
        </h1>
        <p className="mt-1 text-sm text-muted-foreground">
          {t.status.lastSync}:{' '}
          {lastSyncAbs ? (
            <>
              <span className="text-foreground">{lastSyncRel}</span>
              <span className="mx-1.5 text-border">|</span>
              <Num>{lastSyncAbs}</Num>
            </>
          ) : (
            t.status.never
          )}
        </p>
      </div>
      <div className="flex shrink-0 items-center gap-2">
        {isMock ? <Pill tone={tones.reserved}>{t.mock.label}</Pill> : null}
        <Button
          variant="outline"
          size="icon"
          className="size-8"
          onClick={onRefresh}
          disabled={isFetching}
          aria-label={t.common.refresh}
        >
          <RefreshCw className={cn('size-4', isFetching && 'animate-spin')} aria-hidden />
        </Button>
      </div>
    </header>
  );
}
