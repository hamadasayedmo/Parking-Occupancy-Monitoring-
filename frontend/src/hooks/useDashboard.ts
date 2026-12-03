import { useQuery } from '@tanstack/react-query';
import { POLL_INTERVAL_MS } from '@/config';
import { selectProject } from '@/lib/projectSelection';
import { dashboardApi } from '@/services/dashboardApi';

export function useDashboard() {
  const overview = useQuery({
    queryKey: ['dashboard', 'overview'],
    queryFn: ({ signal }) => dashboardApi.getOverview(signal),
    refetchInterval: POLL_INTERVAL_MS,
  });

  const selection = overview.data ? selectProject(overview.data.projects, 'PRJ-ANB') : null;
  const projectId = selection?.kind === 'selected' ? selection.project.projectId : undefined;

  const detail = useQuery({
    queryKey: ['dashboard', 'project', projectId],
    queryFn: ({ signal }) => dashboardApi.getProjectDetail(projectId as string, signal),
    enabled: Boolean(projectId),
    refetchInterval: POLL_INTERVAL_MS,
  });

  const hasProject = Boolean(projectId);
  const isInitialLoading = overview.isPending || (hasProject && detail.isPending);
  const hasData = Boolean(overview.data) && (!hasProject || Boolean(detail.data));
  const error = overview.error ?? detail.error;

  return {
    overview: overview.data,
    project: detail.data,
    isInitialLoading,
    hasData,
    error,
    refetch: () => {
      void overview.refetch();
      if (hasProject) void detail.refetch();
    },
  };
}
