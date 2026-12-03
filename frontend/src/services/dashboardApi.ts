import { request } from './apiClient';
import type { OverallDashboard, ProjectDetailOccupancy } from './types';

export const dashboardApi = {
  /** GET /api/dashboard/overview */
  getOverview: (signal?: AbortSignal) => request<OverallDashboard>('/api/dashboard/overview', { signal }),

  /** GET /api/dashboard/projects/{projectId} */
  getProjectDetail: (projectId: string, signal?: AbortSignal) =>
    request<ProjectDetailOccupancy>(`/api/dashboard/projects/${projectId}`, { signal }),
};
