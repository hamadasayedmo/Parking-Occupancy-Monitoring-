import type { ReactNode } from 'react';
import type { LucideIcon } from 'lucide-react';
import { cn } from '@/lib/utils';

interface SectionProps {
  title: string;
  /** Secondary text shown after the title, e.g. the project name. */
  titleSuffix?: ReactNode;
  subtitle?: string;
  icon?: LucideIcon;
  actions?: ReactNode;
  children: ReactNode;
  className?: string;
  bodyClassName?: string;
}

/** Card-style page section with a consistent header (title, optional subtitle and actions). */
export function Section({
  title,
  titleSuffix,
  subtitle,
  icon: Icon,
  actions,
  children,
  className,
  bodyClassName,
}: SectionProps) {
  return (
    <section className={cn('rounded-xl border bg-card', className)}>
      <header className="flex flex-wrap items-start justify-between gap-3 border-b px-4 py-3.5 sm:px-5">
        <div className="flex min-w-0 items-start gap-2.5">
          {Icon ? <Icon className="mt-1 size-4 shrink-0 text-muted-foreground" aria-hidden /> : null}
          <div className="min-w-0">
            <h2 className="text-[0.95rem] leading-6 font-semibold">
              {title}
              {titleSuffix ? <span className="ms-1.5 font-normal text-muted-foreground">· {titleSuffix}</span> : null}
            </h2>
            {subtitle ? <p className="text-xs leading-5 text-muted-foreground">{subtitle}</p> : null}
          </div>
        </div>
        {actions ? <div className="flex shrink-0 items-center gap-2">{actions}</div> : null}
      </header>
      <div className={cn('p-4 sm:p-5', bodyClassName)}>{children}</div>
    </section>
  );
}
