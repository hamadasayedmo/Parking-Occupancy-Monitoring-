import { Check, CircleOff, Clock, Network, RefreshCw, TriangleAlert } from 'lucide-react';
import { Button } from '@/components/ui/button';
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select';
import { MappingStatusBadge } from '@/components/common/MappingStatusBadge';
import { Num } from '@/components/common/Num';
import { Pill } from '@/components/common/Pill';
import { Section } from '@/components/common/Section';
import type { useMappingMutations } from '@/hooks/useMapping';
import { useLanguage } from '@/i18n/LanguageProvider';
import { fmt } from '@/i18n/messages';
import { formatNumber } from '@/lib/format';
import { tones } from '@/lib/statusStyles';
import { cn } from '@/lib/utils';
import type {
  DiscoveredSpaceGroupAdmin,
  FloorItem,
  MappingStatus,
  ProjectWithFloors,
  SensorOverlapConflict,
} from '@/services/types';
import type { Notifier } from './notifier';

const NO_FLOOR = '__none';

const rowAccent: Record<MappingStatus | 'unmapped', string> = {
  Confirmed: 'before:bg-available',
  PendingConfirmation: 'before:bg-reserved',
  Excluded: 'before:bg-closed',
  unmapped: 'before:bg-border',
};

interface Props {
  project: ProjectWithFloors | null;
  groups: DiscoveredSpaceGroupAdmin[];
  mutations: ReturnType<typeof useMappingMutations>;
  notify: Notifier;
}

function OverlapWarning({ group }: { group: DiscoveredSpaceGroupAdmin }) {
  const { t } = useLanguage();
  if (group.sensorOverlaps.length === 0) return null;

  const describe = (o: SensorOverlapConflict) => {
    const thisIsFirst = o.firstParksolSpaceGroupId === group.parksolSpaceGroupId;
    const otherId = thisIsFirst ? o.secondParksolSpaceGroupId : o.firstParksolSpaceGroupId;
    const otherDesc = thisIsFirst ? o.secondDescription : o.firstDescription;
    return fmt(t.settings.overlapBody, {
      n: o.overlappingSensorDetectorIds.length,
      other: otherId,
      desc: otherDesc ? ` (${otherDesc})` : '',
    });
  };

  return (
    <div
      role="alert"
      className="mt-3 flex gap-2.5 rounded-lg border border-potentially-failed-border bg-potentially-failed-soft px-3 py-2.5 text-xs"
    >
      <TriangleAlert className="mt-0.5 size-4 shrink-0 text-potentially-failed-fg" aria-hidden />
      <div className="space-y-1">
        <div className="font-semibold text-potentially-failed-fg">{t.settings.overlapTitle}</div>
        {group.sensorOverlaps.map((o) => (
          <p key={`${o.firstParksolSpaceGroupId}-${o.secondParksolSpaceGroupId}`} className="text-foreground/80">
            <bdi>{describe(o)}</bdi>
          </p>
        ))}
      </div>
    </div>
  );
}

interface RowProps {
  group: DiscoveredSpaceGroupAdmin;
  floors: FloorItem[];
  project: ProjectWithFloors | null;
  busy: boolean;
  mutations: ReturnType<typeof useMappingMutations>;
  notify: Notifier;
}

function SpaceGroupRow({ group, floors, project, busy, mutations, notify }: RowProps) {
  const { t, dir, locale } = useLanguage();
  const mapping = group.mapping;
  const status: MappingStatus | 'unmapped' = mapping?.status ?? 'unmapped';
  // Mappings that belong to a different project are shown read-only; they never affect this dashboard.
  const inOtherProject = Boolean(mapping && project && mapping.parkingProjectId !== project.id);
  const hint = inOtherProject
    ? fmt(t.settings.otherProject, { name: mapping!.projectName })
    : {
        Confirmed: t.settings.confirmedHint,
        PendingConfirmation: t.settings.pendingHint,
        Excluded: t.settings.excludedHint,
        unmapped: t.settings.unmappedHint,
      }[status];

  // Only offer inactive floors if this group is already mapped to one (so the value renders).
  const options: { id: string; name: string }[] = floors.filter(
    (f) => f.isActive || f.id === mapping?.parkingFloorId,
  );
  if (mapping && !options.some((o) => o.id === mapping.parkingFloorId)) {
    options.push({ id: mapping.parkingFloorId, name: `${mapping.floorName} (${mapping.projectName})` });
  }
  const canConfirm = !group.forDeletion;
  const canChangeStatus = Boolean(mapping) && !inOtherProject;

  const onFloorChange = (value: string) => {
    if (value === NO_FLOOR) {
      if (mapping) {
        mutations.removeMapping.mutate(group.parksolSpaceGroupId, {
          onSuccess: () => notify.success(t.settings.removedMapping),
          onError: notify.error,
        });
      }
      return;
    }
    mutations.assignMapping.mutate(
      {
        groupId: group.parksolSpaceGroupId,
        // Keep the current status when moving floors; new mappings start as pending.
        body: { parkingFloorId: value, status: mapping?.status ?? 'PendingConfirmation' },
      },
      { onSuccess: () => notify.success(t.settings.savedMapping), onError: notify.error },
    );
  };

  const setStatus = (next: MappingStatus) =>
    mutations.updateStatus.mutate(
      { groupId: group.parksolSpaceGroupId, body: { status: next } },
      { onSuccess: () => notify.success(t.settings.savedMapping), onError: notify.error },
    );

  const p = group.previewOccupancy;

  return (
    <li
      className={cn(
        'relative px-4 py-4 before:absolute before:inset-y-3 before:start-0 before:w-[3px] before:rounded-full sm:px-5',
        rowAccent[status],
      )}
    >
      <div className="grid grid-cols-1 gap-4 lg:grid-cols-[minmax(0,1.3fr)_minmax(0,1fr)] lg:items-start">
        {/* Identity and current reading */}
        <div className="min-w-0">
          <div className="font-medium">
            <bdi>{group.description ?? `SpaceGroup #${group.parksolSpaceGroupId}`}</bdi>
          </div>
          <div className="mt-0.5 text-xs text-muted-foreground">
            <Num>#{group.parksolSpaceGroupId}</Num>
            {group.logicalAddress ? (
              <>
                {' · '}
                <bdi>{group.logicalAddress}</bdi>
              </>
            ) : null}
            {' · '}
            <Num>{group.spaceGroupType}</Num>
            {' · '}
            <Num>{group.discoveredSensorCount}</Num> {t.common.sensors}
          </div>
          <div className="mt-2 flex flex-wrap items-center gap-1.5">
            {p.isOperational ? (
              <span className="flex items-center gap-3 text-xs">
                <span className="text-muted-foreground">{t.settings.preview}:</span>
                <span className="flex items-center gap-1">
                  <span className="size-2 rounded-full bg-occupied" aria-hidden />
                  {t.common.occupied}{' '}
                  <Num className="font-semibold text-occupied-fg">{formatNumber(p.occupiedSpaces, locale)}</Num>
                </span>
                <span className="flex items-center gap-1">
                  <span className="size-2 rounded-full bg-available" aria-hidden />
                  {t.common.available}{' '}
                  <Num className="font-semibold text-available-fg">{formatNumber(p.availableSpaces, locale)}</Num>
                </span>
              </span>
            ) : (
              <Pill tone={tones.failed}>{t.dashboard.notOperational}</Pill>
            )}
            {!group.active ? <Pill tone={tones.closed}>{t.settings.notActiveInParksol}</Pill> : null}
            {group.forDeletion ? <Pill tone={tones.failed}>{t.settings.forDeletion}</Pill> : null}
            {group.configured === false ? <Pill tone={tones.closed}>{t.settings.notConfigured}</Pill> : null}
          </div>
        </div>

        {/* Mapping: floor, status, actions */}
        <div className="min-w-0 space-y-2.5">
          <div className="flex flex-wrap items-center gap-2">
            <MappingStatusBadge status={status} />
            <span className="text-xs text-muted-foreground">
              <bdi>{hint}</bdi>
            </span>
          </div>
          <Select dir={dir} value={mapping?.parkingFloorId ?? NO_FLOOR} onValueChange={onFloorChange} disabled={busy || !project}>
            <SelectTrigger
              className="w-full min-w-0 bg-card"
              aria-label={`${t.settings.assignedFloor}: ${group.description ?? group.parksolSpaceGroupId}`}
            >
              <SelectValue placeholder={t.settings.selectFloor} />
            </SelectTrigger>
            <SelectContent>
              <SelectItem value={NO_FLOOR}>{t.settings.unassigned}</SelectItem>
              {options.map((f) => (
                <SelectItem key={f.id} value={f.id}>
                  {f.name}
                </SelectItem>
              ))}
            </SelectContent>
          </Select>
          {canChangeStatus ? (
            <div className="flex flex-wrap gap-2">
              {mapping!.status !== 'Confirmed' ? (
                <Button
                  size="sm"
                  className="bg-available-fg text-white hover:bg-available-fg/90"
                  disabled={busy || !canConfirm}
                  onClick={() => setStatus('Confirmed')}
                  title={!canConfirm ? t.settings.forDeletion : undefined}
                >
                  <Check aria-hidden />
                  {t.settings.confirm}
                </Button>
              ) : null}
              {mapping!.status !== 'Excluded' ? (
                <Button size="sm" variant="outline" disabled={busy} onClick={() => setStatus('Excluded')}>
                  <CircleOff aria-hidden />
                  {t.settings.exclude}
                </Button>
              ) : null}
              {mapping!.status !== 'PendingConfirmation' ? (
                <Button size="sm" variant="ghost" disabled={busy} onClick={() => setStatus('PendingConfirmation')}>
                  <Clock aria-hidden />
                  {t.settings.markPending}
                </Button>
              ) : null}
            </div>
          ) : null}
        </div>
      </div>
      <OverlapWarning group={group} />
    </li>
  );
}

function Count({ label, value, tone }: { label: string; value: number; tone?: string }) {
  return (
    <div className="rounded-lg border bg-background px-3 py-2">
      <div className="text-xs text-muted-foreground">{label}</div>
      <Num className={cn('text-lg leading-7 font-semibold', tone)}>{value}</Num>
    </div>
  );
}

export function SpaceGroupsCard({ project, groups, mutations, notify }: Props) {
  const { t } = useLanguage();
  const busy = Object.values(mutations).some((m) => m.isPending);
  const floors = project?.floors ?? [];

  const counts = {
    total: groups.length,
    confirmed: groups.filter((g) => g.mapping?.status === 'Confirmed').length,
    pending: groups.filter((g) => g.mapping?.status === 'PendingConfirmation').length,
    unmapped: groups.filter((g) => !g.mapping).length,
  };

  const syncNow = () =>
    mutations.triggerSync.mutate(undefined, {
      onSuccess: (result) => {
        if (result.wasAlreadyRunning) notify.success(t.settings.syncAlreadyRunning);
        else if (!result.succeeded) notify.failure(t.settings.syncFailed, result.errorMessage);
        else notify.success(fmt(t.settings.syncStarted, { n: result.spaceGroupsProcessed }));
      },
      onError: notify.error,
    });

  return (
    <Section
      title={t.settings.groupsTitle}
      subtitle={t.settings.groupsSubtitle}
      icon={Network}
      actions={
        <Button size="sm" variant="outline" onClick={syncNow} disabled={busy}>
          <RefreshCw className={mutations.triggerSync.isPending ? 'animate-spin' : undefined} aria-hidden />
          {t.settings.syncNow}
        </Button>
      }
      bodyClassName="p-0"
    >
      <div className="grid grid-cols-2 gap-2 border-b p-4 sm:grid-cols-4 sm:px-5">
        <Count label={t.settings.countDiscovered} value={counts.total} />
        <Count label={t.settings.countConfirmed} value={counts.confirmed} tone="text-available-fg" />
        <Count label={t.settings.countPending} value={counts.pending} tone="text-reserved-fg" />
        <Count label={t.settings.countUnmapped} value={counts.unmapped} tone="text-muted-foreground" />
      </div>
      {groups.length === 0 ? (
        <p className="p-5 text-sm text-muted-foreground">{t.settings.groupsEmpty}</p>
      ) : (
        <ul className="divide-y">
          {groups.map((g) => (
            <SpaceGroupRow
              key={g.spaceGroupEntityId}
              group={g}
              floors={floors}
              project={project}
              busy={busy}
              mutations={mutations}
              notify={notify}
            />
          ))}
        </ul>
      )}
    </Section>
  );
}
