import { OccupancyMetrics } from '@/components/dashboard/OccupancyMetrics';
import { useLanguage } from '@/i18n/LanguageProvider';
import type { OccupancyMetrics as Metrics } from '@/services/types';

export function KpiCards({ occupancy }: { occupancy: Metrics }) {
  const { t } = useLanguage();

  return (
    <section>
      <h2 className="mb-2 text-base font-semibold text-foreground">{t.common.total}</h2>
      <div className="rounded-xl bg-card p-6 shadow-[0_12px_32px_rgb(33_33_33_/_0.08)]">
        <OccupancyMetrics
          occupied={occupancy.occupiedSpaces}
          available={occupancy.availableSpaces}
          barLabel={`${t.common.occupied} ${occupancy.occupiedSpaces} / ${t.common.available} ${occupancy.availableSpaces}`}
        />
      </div>
    </section>
  );
}
