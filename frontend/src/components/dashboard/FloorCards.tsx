import { OccupancyMetrics } from '@/components/dashboard/OccupancyMetrics';
import { useLanguage } from '@/i18n/LanguageProvider';
import { displayFloorName } from '@/lib/floorName';
import { cn } from '@/lib/utils';
import type { FloorOccupancy } from '@/services/types';

export function FloorCards({ floors }: { floors: FloorOccupancy[] }) {
  const { t, lang } = useLanguage();
  const sorted = [...floors].sort(
    (a, b) => Number(b.isActive) - Number(a.isActive) || a.displayOrder - b.displayOrder,
  );

  if (sorted.length === 0) {
    return <p className="text-sm text-muted-foreground">{t.dashboard.floorsEmpty}</p>;
  }

  return (
    <ul className="grid grid-cols-1 gap-6 sm:grid-cols-2">
      {sorted.map((floor, index) => {
        const o = floor.occupancy;
        const hasData = floor.isActive && o.totalSpaces > 0;
        const title = displayFloorName(floor.code, floor.name, lang);
        return (
          <li key={floor.floorId} className={cn(!floor.isActive && 'opacity-55')} style={{ animationDelay: `${index * 45}ms` }}>
            <h3 className="mb-2 text-base font-semibold text-foreground">
              <bdi>{title}</bdi>
            </h3>
            <article className="floor-card rounded-xl bg-card p-6 shadow-[0_12px_32px_rgb(33_33_33_/_0.08)]">
              {hasData ? (
                <OccupancyMetrics
                  occupied={o.occupiedSpaces}
                  available={o.availableSpaces}
                  barLabel={`${title}: ${t.common.occupied} ${o.occupiedSpaces} / ${t.common.available} ${o.availableSpaces}`}
                />
              ) : (
                <p className="text-sm text-muted-foreground">
                  {floor.isActive ? t.dashboard.floorNoData : t.dashboard.floorInactive}
                </p>
              )}
            </article>
          </li>
        );
      })}
    </ul>
  );
}
