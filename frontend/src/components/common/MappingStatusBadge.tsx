import { CircleCheck, CircleDashed, CircleMinus, Clock } from 'lucide-react';
import { useLanguage } from '@/i18n/LanguageProvider';
import { cn } from '@/lib/utils';
import type { MappingStatus } from '@/services/types';

const styles: Record<MappingStatus | 'unmapped', { className: string; icon: typeof Clock }> = {
  Confirmed: { className: 'border-available-border bg-available-soft text-available-fg', icon: CircleCheck },
  PendingConfirmation: { className: 'border-reserved-border bg-reserved-soft text-reserved-fg', icon: Clock },
  Excluded: { className: 'border-closed-border bg-closed-soft text-closed-fg', icon: CircleMinus },
  unmapped: { className: 'border-dashed border-input bg-card text-muted-foreground', icon: CircleDashed },
};

export function MappingStatusBadge({ status, className }: { status: MappingStatus | 'unmapped'; className?: string }) {
  const { t } = useLanguage();
  const { className: tone, icon: Icon } = styles[status];
  return (
    <span
      className={cn(
        'inline-flex shrink-0 items-center gap-1 rounded-full border px-2 py-0.5 text-xs font-medium whitespace-nowrap',
        tone,
        className,
      )}
    >
      <Icon className="size-3.5" aria-hidden />
      {t.mappingStatus[status]}
    </span>
  );
}
