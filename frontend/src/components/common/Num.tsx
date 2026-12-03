import type { ReactNode } from 'react';
import { cn } from '@/lib/utils';

/** Numbers, percentages and ids stay left-to-right inside RTL text so they never get reordered. */
export function Num({ children, className }: { children: ReactNode; className?: string }) {
  return (
    <span dir="ltr" className={cn('inline-block tabular-nums', className)}>
      {children}
    </span>
  );
}
