import { Languages } from 'lucide-react';
import { Button } from '@/components/ui/button';
import { Skeleton } from '@/components/ui/skeleton';
import { ErrorAlert } from '@/components/common/ErrorAlert';
import { MockDataStrip } from '@/components/common/MockDataStrip';
import { FloorCards } from '@/components/dashboard/FloorCards';
import { KpiCards } from '@/components/dashboard/KpiCards';
import { useDashboard } from '@/hooks/useDashboard';
import { useLanguage } from '@/i18n/LanguageProvider';

export function DashboardPage() {
  const { t, toggleLanguage } = useLanguage();
  const d = useDashboard();

  return (
    <div className="space-y-6">
      <div className="flex items-center justify-between gap-3">
        <img src="/logo.webp" alt="eTech" className="h-9 w-auto max-w-40 object-contain object-start" />
        <Button variant="ghost" size="sm" onClick={toggleLanguage} className="text-muted-foreground">
          <Languages aria-hidden />
          {t.app.switchLanguage}
        </Button>
      </div>

      {d.isInitialLoading ? (
        <div className="space-y-6" aria-busy="true">
          <Skeleton className="h-36 w-full rounded-xl" />
          <div className="grid grid-cols-1 gap-5 sm:grid-cols-2">
            {[0, 1, 2, 3].map((i) => (
              <Skeleton key={i} className="h-32 rounded-xl" />
            ))}
          </div>
        </div>
      ) : !d.hasData || !d.overview || !d.project ? (
        <ErrorAlert error={d.error} title={t.dashboard.loadErrorTitle} onRetry={d.refetch} />
      ) : (
        <>
          {d.project.isMockData ? <MockDataStrip /> : null}
          <KpiCards occupancy={d.project.occupancy} />
          <FloorCards floors={d.project.floors} />
        </>
      )}
    </div>
  );
}
