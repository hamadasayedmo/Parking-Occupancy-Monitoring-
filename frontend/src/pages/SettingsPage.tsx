import { useEffect, useMemo, useState } from 'react';
import { CircleCheck, ShieldCheck, X } from 'lucide-react';
import { Button } from '@/components/ui/button';
import { Skeleton } from '@/components/ui/skeleton';
import { ErrorAlert } from '@/components/common/ErrorAlert';
import { MockDataStrip } from '@/components/common/MockDataStrip';
import { ProjectConfigurationState } from '@/components/common/ProjectConfigurationState';
import { FloorsCard } from '@/components/settings/FloorsCard';
import { ProjectCreateCard } from '@/components/settings/ProjectCreateCard';
import { SpaceGroupsCard } from '@/components/settings/SpaceGroupsCard';
import type { Notifier } from '@/components/settings/notifier';
import { useMappingMutations, useProjects, useSpaceGroups } from '@/hooks/useMapping';
import { useLanguage } from '@/i18n/LanguageProvider';
import { useMonitoredProjectCode } from '@/hooks/useMonitoredProjectCode';
import { CONFIGURED_PROJECT_CODE, selectProject } from '@/lib/projectSelection';

type Notice =
  | { kind: 'success'; text: string }
  | { kind: 'error'; error: unknown }
  | { kind: 'failure'; text: string; detail: string | null };

export function SettingsPage() {
  const { t } = useLanguage();
  const projects = useProjects();
  const spaceGroups = useSpaceGroups();
  const mutations = useMappingMutations();
  const { code: monitoredCode, choose: chooseProject } = useMonitoredProjectCode();
  const [notice, setNotice] = useState<Notice | null>(null);

  // Success messages fade away on their own; errors stay until dismissed.
  useEffect(() => {
    if (notice?.kind !== 'success') return;
    const id = window.setTimeout(() => setNotice(null), 5000);
    return () => window.clearTimeout(id);
  }, [notice]);

  const notify = useMemo<Notifier>(
    () => ({
      success: (text) => setNotice({ kind: 'success', text }),
      error: (error) => setNotice({ kind: 'error', error }),
      failure: (text, detail) => setNotice({ kind: 'failure', text, detail: detail ?? null }),
    }),
    [],
  );

  if (projects.isPending || spaceGroups.isPending) {
    return (
      <div className="space-y-4" aria-busy="true">
        <Skeleton className="h-16 w-full rounded-xl" />
        <Skeleton className="h-48 w-full rounded-xl" />
        <Skeleton className="h-72 w-full rounded-xl" />
      </div>
    );
  }

  if (!projects.data || !spaceGroups.data) {
    return (
      <ErrorAlert
        error={projects.error ?? spaceGroups.error}
        title={t.dashboard.loadErrorTitle}
        onRetry={() => {
          void projects.refetch();
          void spaceGroups.refetch();
        }}
      />
    );
  }

  // Same single-project rule as the dashboard.
  const selection = selectProject(projects.data, monitoredCode);
  const project = selection.kind === 'selected' ? selection.project : null;
  const isMock = spaceGroups.data.some((g) => g.dataSourceMode === 'Mock');
  const canCreateProject = selection.kind === 'none' || selection.kind === 'notFound';

  return (
    <div className="space-y-5">
      {isMock ? <MockDataStrip /> : null}

      <header>
        <h1 className="text-2xl leading-tight font-semibold tracking-tight">{t.settings.title}</h1>
        <p className="mt-1.5 max-w-3xl text-sm text-muted-foreground">{t.settings.intro}</p>
        <p className="mt-2 flex items-start gap-1.5 text-xs text-muted-foreground">
          <ShieldCheck className="mt-0.5 size-3.5 shrink-0" aria-hidden />
          {t.settings.adminNote}
        </p>
      </header>

      {notice?.kind === 'success' ? (
        <div
          aria-live="polite"
          className="flex items-center gap-2.5 rounded-lg border border-available-border bg-available-soft px-3.5 py-2.5 text-sm"
        >
          <CircleCheck className="size-4 shrink-0 text-available-fg" aria-hidden />
          <span className="flex-1">{notice.text}</span>
          <Button size="icon" variant="ghost" className="size-7" onClick={() => setNotice(null)} aria-label={t.common.dismiss}>
            <X aria-hidden />
          </Button>
        </div>
      ) : null}
      {notice?.kind === 'error' ? <ErrorAlert error={notice.error} onDismiss={() => setNotice(null)} /> : null}
      {notice?.kind === 'failure' ? (
        <ErrorAlert title={notice.text} detail={notice.detail} onDismiss={() => setNotice(null)} />
      ) : null}

      {selection.kind === 'ambiguous' || selection.kind === 'notFound' ? (
        <ProjectConfigurationState selection={selection} onSelectProject={chooseProject} />
      ) : null}

      {project ? <FloorsCard project={project} mutations={mutations} onSaved={notify.success} /> : null}

      {canCreateProject ? (
        <ProjectCreateCard
          defaultCode={selection.kind === 'notFound' ? selection.code : (CONFIGURED_PROJECT_CODE ?? '')}
          isSaving={mutations.createProject.isPending}
          error={mutations.createProject.error}
          onSubmit={(values) =>
            mutations.createProject.mutate(
              { code: values.code, name: values.name, isActive: true },
              { onSuccess: () => notify.success(t.settings.savedProject) },
            )
          }
        />
      ) : null}

      {selection.kind !== 'ambiguous' ? (
        <SpaceGroupsCard project={project} groups={spaceGroups.data} mutations={mutations} notify={notify} />
      ) : null}
    </div>
  );
}
