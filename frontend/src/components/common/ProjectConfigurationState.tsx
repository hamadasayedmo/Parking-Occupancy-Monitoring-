import { Building2, Settings2 } from 'lucide-react';
import { Button } from '@/components/ui/button';
import { useLanguage } from '@/i18n/LanguageProvider';
import { fmt } from '@/i18n/messages';
import type { ProjectSelection } from '@/lib/projectSelection';

interface Props {
  selection: Exclude<ProjectSelection<unknown>, { kind: 'selected' }>;
  onOpenSettings?: () => void;
  onSelectProject?: (code: string) => void;
}

/** Shown instead of figures whenever the monitored project cannot be determined unambiguously. */
export function ProjectConfigurationState({ selection, onOpenSettings, onSelectProject }: Props) {
  const { t, lang } = useLanguage();
  const codes =
    selection.kind === 'none' || selection.availableCodes.length === 0
      ? t.project.noCodes
      : selection.availableCodes.join(lang === 'ar' ? '، ' : ', ');

  const { title, body } =
    selection.kind === 'none'
      ? { title: t.project.noneTitle, body: t.project.noneBody }
      : selection.kind === 'ambiguous'
        ? { title: t.project.ambiguousTitle, body: fmt(t.project.ambiguousBody, { codes }) }
        : { title: t.project.notFoundTitle, body: fmt(t.project.notFoundBody, { code: selection.code, codes }) };

  const pickableCodes = selection.kind === 'none' ? [] : selection.availableCodes;

  return (
    <div className="flex flex-col items-center rounded-xl border border-dashed bg-card px-6 py-12 text-center">
      <span className="mb-4 rounded-full bg-muted p-3 text-muted-foreground">
        <Building2 className="size-6" aria-hidden />
      </span>
      <h2 className="text-lg font-semibold">{title}</h2>
      <p className="mt-2 max-w-xl text-sm text-muted-foreground" dir="auto">
        {body}
      </p>
      {onSelectProject && pickableCodes.length > 0 ? (
        <div className="mt-5 flex flex-wrap justify-center gap-2">
          {pickableCodes.map((code) => (
            <Button key={code} type="button" variant="outline" onClick={() => onSelectProject(code)}>
              {code}
            </Button>
          ))}
        </div>
      ) : null}
      {onOpenSettings && selection.kind === 'none' ? (
        <Button className="mt-5" variant="outline" onClick={onOpenSettings}>
          <Settings2 aria-hidden />
          {t.dashboard.goToSettings}
        </Button>
      ) : null}
    </div>
  );
}
