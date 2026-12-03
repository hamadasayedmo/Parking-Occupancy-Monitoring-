import type { ReactNode } from 'react';
import { cn } from '@/lib/utils';
import type { StatusTone } from '@/lib/statusStyles';

/** Small labelled indicator: coloured dot + text. Never colour-only. */
export function Pill({
  tone,
  children,
  className,
}: {
  tone?: StatusTone;
  children: ReactNode;
  className?: string;
}) {
  return (
    <span
      className={cn(
        'inline-flex items-center gap-1.5 rounded-full border px-2.5 py-0.5 text-xs font-medium whitespace-nowrap',
        tone ? [tone.soft, tone.border, tone.text] : 'border-border bg-card text-muted-foreground',
        className,
      )}
    >
      {tone ? <span className={cn('size-1.5 rounded-full', tone.dot)} aria-hidden /> : null}
      {children}
    </span>
  );
}
