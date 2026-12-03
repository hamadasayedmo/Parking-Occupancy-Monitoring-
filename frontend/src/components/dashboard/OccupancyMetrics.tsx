import { Num } from '@/components/common/Num';
import { OccupancyBar } from '@/components/common/OccupancyBar';
import { useLanguage } from '@/i18n/LanguageProvider';
import { formatNumber } from '@/lib/format';

export function OccupancyMetrics({
  occupied,
  available,
  barLabel,
}: {
  occupied: number;
  available: number;
  barLabel: string;
}) {
  const { t, locale } = useLanguage();

  return (
    <div className="space-y-4">
      <div className="flex gap-8">
        <div className="min-w-0 flex-1 text-start">
          <p className="text-sm text-muted-foreground">{t.common.occupied}</p>
          <Num className="mt-1.5 text-3xl leading-none font-semibold text-occupied-fg">
            {formatNumber(occupied, locale)}
          </Num>
        </div>
        <div className="min-w-0 flex-1 text-start">
          <p className="text-sm text-muted-foreground">{t.common.available}</p>
          <Num className="mt-1.5 text-3xl leading-none font-semibold text-available-fg">
            {formatNumber(available, locale)}
          </Num>
        </div>
      </div>
      <OccupancyBar occupied={occupied} available={available} label={barLabel} />
    </div>
  );
}
