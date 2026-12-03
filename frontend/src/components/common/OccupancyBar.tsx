import { cn } from '@/lib/utils';

interface OccupancyBarProps {
  occupied: number;
  available: number;
  size?: 'sm' | 'md';
  className?: string;
  label?: string;
}

/**
 * Occupied (red) and available (green) as exact shares of operational capacity.
 * Starts at the inline-start edge, so it fills right-to-left in Arabic.
 */
export function OccupancyBar({ occupied, available, size = 'md', className, label }: OccupancyBarProps) {
  const total = occupied + available;
  const occupiedPct = total > 0 ? (occupied / total) * 100 : 0;
  return (
    <div
      className={cn('flex w-full overflow-hidden rounded-full bg-muted', size === 'sm' ? 'h-1.5' : 'h-2.5', className)}
      role="img"
      aria-label={label ?? `${occupied} / ${total}`}
    >
      {total > 0 ? (
        <>
          <div
            className="h-full bg-occupied transition-[width] duration-500 ease-out"
            style={{ width: `${occupiedPct}%` }}
          />
          <div className="h-full flex-1 bg-available" />
        </>
      ) : null}
    </div>
  );
}
