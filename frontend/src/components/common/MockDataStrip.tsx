import { useLanguage } from '@/i18n/LanguageProvider';

export function MockDataStrip() {
  const { t } = useLanguage();
  return (
    <p role="note" className="rounded-lg bg-muted px-3 py-2 text-sm text-muted-foreground">
      {t.mock.label} — {t.mock.body}
    </p>
  );
}
