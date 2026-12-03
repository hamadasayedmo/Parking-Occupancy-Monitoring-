import type {
  DiscoveredSpaceGroupAdmin,
  MappedSpaceGroupSummary,
  ProjectDetailOccupancy,
  SyncStatusSummary,
} from '@/services/types';

/** Confirmed groups on active floors - exactly the set the backend sums into the totals. */
export function countedGroups(project: ProjectDetailOccupancy): MappedSpaceGroupSummary[] {
  return project.floors
    .filter((f) => f.isActive)
    .flatMap((f) => f.spaceGroups)
    .filter((g) => g.mappingStatus === 'Confirmed');
}

export function pendingGroupCount(project: ProjectDetailOccupancy): number {
  return project.floors.flatMap((f) => f.spaceGroups).filter((g) => g.mappingStatus === 'PendingConfirmation').length;
}

/**
 * A sync can succeed while individual SpaceGroups fail; those keep their previous snapshot.
 * A group is "lagging" when its own last update is older than the last successful sync by
 * more than one sync interval (min 30 s) - i.e. it missed at least one cycle.
 */
export function isGroupLagging(group: MappedSpaceGroupSummary, sync: SyncStatusSummary): boolean {
  if (!sync.lastSuccessfulSyncAtUtc) return false;
  const lastSuccess = Date.parse(sync.lastSuccessfulSyncAtUtc);
  const groupSynced = Date.parse(group.lastSyncedAtUtc);
  if (Number.isNaN(lastSuccess) || Number.isNaN(groupSynced)) return false;
  const toleranceMs = Math.max(sync.syncIntervalSeconds, 30) * 1000;
  return lastSuccess - groupSynced > toleranceMs;
}

export interface ConfirmedOverlap {
  firstId: number;
  secondId: number;
  sensorCount: number;
}

/**
 * The backend blocks confirming a group that overlaps an already-confirmed one, but sensor
 * membership can change in Parksol after confirmation. Detect confirmed pairs inside the
 * monitored project that now share sensors (they would be double counted).
 */
export function findConfirmedOverlaps(
  groups: readonly DiscoveredSpaceGroupAdmin[],
  projectId: string,
): ConfirmedOverlap[] {
  const confirmedIds = new Set(
    groups
      .filter((g) => g.mapping?.status === 'Confirmed' && g.mapping.parkingProjectId === projectId)
      .map((g) => g.parksolSpaceGroupId),
  );
  const seen = new Set<string>();
  const result: ConfirmedOverlap[] = [];
  for (const g of groups) {
    for (const o of g.sensorOverlaps) {
      if (!confirmedIds.has(o.firstParksolSpaceGroupId) || !confirmedIds.has(o.secondParksolSpaceGroupId)) continue;
      const [a, b] = [o.firstParksolSpaceGroupId, o.secondParksolSpaceGroupId].sort((x, y) => x - y);
      const key = `${a}-${b}`;
      if (seen.has(key)) continue;
      seen.add(key);
      result.push({ firstId: a, secondId: b, sensorCount: o.overlappingSensorDetectorIds.length });
    }
  }
  return result;
}
