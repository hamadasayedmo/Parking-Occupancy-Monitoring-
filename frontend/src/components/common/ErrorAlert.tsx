import { CircleAlert } from 'lucide-react';
import { Alert, AlertDescription, AlertTitle } from '@/components/ui/alert';
import { Button } from '@/components/ui/button';
import { useLanguage } from '@/i18n/LanguageProvider';
import { describeError } from '@/lib/errors';

interface ErrorAlertProps {
  /** A thrown error (ApiError is localized). Omit when passing plain `title`/`detail`. */
  error?: unknown;
  title?: string;
  detail?: string | null;
  onRetry?: () => void;
  onDismiss?: () => void;
}

export function ErrorAlert({ error, title, detail, onRetry, onDismiss }: ErrorAlertProps) {
  const { t } = useLanguage();
  const described = error !== undefined ? describeError(error, t) : null;
  const heading = title ?? described?.message ?? t.errors.unknown;
  const body = title ? described?.message : null;
  const technical = detail ?? described?.detail ?? null;

  return (
    <Alert className="border-destructive/40 bg-destructive/5 text-destructive">
      <CircleAlert />
      <AlertTitle>{heading}</AlertTitle>
      <AlertDescription className="text-foreground/80">
        {body ? <p>{body}</p> : null}
        {technical ? (
          <p className="mt-1 text-xs text-muted-foreground">
            {t.common.technicalDetail}: <span dir="auto">{technical}</span>
          </p>
        ) : null}
        {onRetry || onDismiss ? (
          <div className="mt-2 flex gap-2">
            {onRetry ? (
              <Button size="sm" variant="outline" onClick={onRetry}>
                {t.common.retry}
              </Button>
            ) : null}
            {onDismiss ? (
              <Button size="sm" variant="ghost" onClick={onDismiss}>
                {t.common.dismiss}
              </Button>
            ) : null}
          </div>
        ) : null}
      </AlertDescription>
    </Alert>
  );
}
