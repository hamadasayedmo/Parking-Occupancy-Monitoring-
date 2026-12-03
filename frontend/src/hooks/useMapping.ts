import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { SETTINGS_REFRESH_MS } from '@/config';
import { mappingApi } from '@/services/mappingApi';
import type {
  AssignSpaceGroupMappingRequest,
  SaveFloorRequest,
  SaveProjectRequest,
  UpdateMappingStatusRequest,
} from '@/services/types';

export function useProjects() {
  return useQuery({
    queryKey: ['projects'],
    queryFn: ({ signal }) => mappingApi.getProjects(signal),
    refetchInterval: SETTINGS_REFRESH_MS,
  });
}

export function useSpaceGroups() {
  return useQuery({
    queryKey: ['spacegroups'],
    queryFn: ({ signal }) => mappingApi.getSpaceGroups(signal),
    refetchInterval: SETTINGS_REFRESH_MS,
  });
}

/** Every mapping/floor change can alter dashboard numbers, so refresh all three caches. */
function useInvalidateAll() {
  const queryClient = useQueryClient();
  return () =>
    Promise.all([
      queryClient.invalidateQueries({ queryKey: ['projects'] }),
      queryClient.invalidateQueries({ queryKey: ['spacegroups'] }),
      queryClient.invalidateQueries({ queryKey: ['dashboard'] }),
    ]);
}

export function useMappingMutations() {
  const invalidate = useInvalidateAll();

  const createProject = useMutation({
    mutationFn: (body: SaveProjectRequest) => mappingApi.createProject(body),
    onSuccess: invalidate,
  });

  const createFloor = useMutation({
    mutationFn: (v: { projectId: string; body: SaveFloorRequest }) =>
      mappingApi.createFloor(v.projectId, v.body),
    onSuccess: invalidate,
  });

  const updateFloor = useMutation({
    mutationFn: (v: { projectId: string; floorId: string; body: SaveFloorRequest }) =>
      mappingApi.updateFloor(v.projectId, v.floorId, v.body),
    onSuccess: invalidate,
  });

  const assignMapping = useMutation({
    mutationFn: (v: { groupId: number; body: AssignSpaceGroupMappingRequest }) =>
      mappingApi.assignMapping(v.groupId, v.body),
    onSuccess: invalidate,
  });

  const updateStatus = useMutation({
    mutationFn: (v: { groupId: number; body: UpdateMappingStatusRequest }) =>
      mappingApi.updateMappingStatus(v.groupId, v.body),
    onSuccess: invalidate,
  });

  const removeMapping = useMutation({
    mutationFn: (groupId: number) => mappingApi.removeMapping(groupId),
    onSuccess: invalidate,
  });

  const triggerSync = useMutation({
    mutationFn: () => mappingApi.triggerSync(),
    onSuccess: invalidate,
  });

  return { createProject, createFloor, updateFloor, assignMapping, updateStatus, removeMapping, triggerSync };
}
