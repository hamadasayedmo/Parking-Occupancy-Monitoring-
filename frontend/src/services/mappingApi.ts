import { request } from './apiClient';
import type {
  AssignSpaceGroupMappingRequest,
  DiscoveredSpaceGroupAdmin,
  FloorItem,
  ProjectWithFloors,
  SaveFloorRequest,
  SaveProjectRequest,
  SpaceGroupMappingAdminInfo,
  SyncTriggerResult,
  UpdateMappingStatusRequest,
} from './types';

// Read endpoints are public. Write endpoints require the admin key, which is added
// server-side by the dev proxy / production reverse proxy - never by this code.
export const mappingApi = {
  /** GET /api/projects */
  getProjects: (signal?: AbortSignal) => request<ProjectWithFloors[]>('/api/projects', { signal }),

  /** POST /api/projects */
  createProject: (body: SaveProjectRequest) =>
    request<ProjectWithFloors>('/api/projects', { method: 'POST', body }),

  /** POST /api/projects/{projectId}/floors */
  createFloor: (projectId: string, body: SaveFloorRequest) =>
    request<FloorItem>(`/api/projects/${projectId}/floors`, { method: 'POST', body }),

  /** PUT /api/projects/{projectId}/floors/{floorId} */
  updateFloor: (projectId: string, floorId: string, body: SaveFloorRequest) =>
    request<FloorItem>(`/api/projects/${projectId}/floors/${floorId}`, { method: 'PUT', body }),

  /** GET /api/spacegroups */
  getSpaceGroups: (signal?: AbortSignal) =>
    request<DiscoveredSpaceGroupAdmin[]>('/api/spacegroups', { signal }),

  /** PUT /api/spacegroups/{id}/mapping */
  assignMapping: (parksolSpaceGroupId: number, body: AssignSpaceGroupMappingRequest) =>
    request<SpaceGroupMappingAdminInfo>(`/api/spacegroups/${parksolSpaceGroupId}/mapping`, {
      method: 'PUT',
      body,
    }),

  /** PATCH /api/spacegroups/{id}/mapping/status */
  updateMappingStatus: (parksolSpaceGroupId: number, body: UpdateMappingStatusRequest) =>
    request<SpaceGroupMappingAdminInfo>(`/api/spacegroups/${parksolSpaceGroupId}/mapping/status`, {
      method: 'PATCH',
      body,
    }),

  /** DELETE /api/spacegroups/{id}/mapping */
  removeMapping: (parksolSpaceGroupId: number) =>
    request<void>(`/api/spacegroups/${parksolSpaceGroupId}/mapping`, { method: 'DELETE' }),

  /** POST /api/sync/trigger */
  triggerSync: () => request<SyncTriggerResult>('/api/sync/trigger', { method: 'POST' }),
};
