import { useState } from 'react';
import { Layers, Pencil, Plus } from 'lucide-react';
import { Button } from '@/components/ui/button';
import { Num } from '@/components/common/Num';
import { Pill } from '@/components/common/Pill';
import { Section } from '@/components/common/Section';
import type { useMappingMutations } from '@/hooks/useMapping';
import { useLanguage } from '@/i18n/LanguageProvider';
import { tones } from '@/lib/statusStyles';
import { cn } from '@/lib/utils';
import type { FloorItem, ProjectWithFloors, SaveFloorRequest } from '@/services/types';
import { FloorDialog } from './FloorDialog';
import type { FloorFormValues } from './floorSchema';

interface Props {
  project: ProjectWithFloors;
  mutations: ReturnType<typeof useMappingMutations>;
  onSaved: (message: string) => void;
}

function toRequest(values: FloorFormValues): SaveFloorRequest {
  return {
    code: values.code,
    name: values.name,
    description: values.description || null,
    displayOrder: values.displayOrder,
    isActive: values.isActive,
  };
}

export function FloorsCard({ project, mutations, onSaved }: Props) {
  const { t } = useLanguage();
  const [dialogOpen, setDialogOpen] = useState(false);
  const [editing, setEditing] = useState<FloorItem | null>(null);

  const floors = [...project.floors].sort((a, b) => a.displayOrder - b.displayOrder || a.name.localeCompare(b.name));
  const nextOrder = floors.length === 0 ? 1 : Math.max(...floors.map((f) => f.displayOrder)) + 1;
  const activeMutation = editing ? mutations.updateFloor : mutations.createFloor;

  const openDialog = (floor: FloorItem | null) => {
    mutations.createFloor.reset();
    mutations.updateFloor.reset();
    setEditing(floor);
    setDialogOpen(true);
  };

  const handleSubmit = (values: FloorFormValues) => {
    const body = toRequest(values);
    const done = () => {
      setDialogOpen(false);
      onSaved(t.settings.savedFloor);
    };
    if (editing) {
      mutations.updateFloor.mutate({ projectId: project.id, floorId: editing.id, body }, { onSuccess: done });
    } else {
      mutations.createFloor.mutate({ projectId: project.id, body }, { onSuccess: done });
    }
  };

  return (
    <Section
      title={t.settings.floorsTitle}
      subtitle={t.settings.floorsSubtitle}
      icon={Layers}
      actions={
        <Button size="sm" onClick={() => openDialog(null)}>
          <Plus aria-hidden />
          {t.settings.floorAdd}
        </Button>
      }
      titleSuffix={<bdi>{project.name}</bdi>}
      bodyClassName="p-0"
    >
      {floors.length === 0 ? (
        <p className="p-5 text-sm text-muted-foreground">{t.settings.floorsEmpty}</p>
      ) : (
        <ul className="divide-y">
          {floors.map((floor) => (
            <li
              key={floor.id}
              className={cn('flex items-center gap-3 px-4 py-3 sm:px-5', !floor.isActive && 'bg-muted/40')}
            >
              <Num className="flex size-8 shrink-0 items-center justify-center rounded-lg bg-muted text-sm font-semibold text-foreground/70">
                {floor.displayOrder}
              </Num>
              <div className="min-w-0 flex-1">
                <div className="truncate font-medium">
                  <bdi>{floor.name}</bdi>
                </div>
                <div className="text-xs text-muted-foreground">
                  <Num>{floor.code}</Num>
                  {floor.description ? (
                    <>
                      {' · '}
                      <bdi>{floor.description}</bdi>
                    </>
                  ) : null}
                </div>
              </div>
              <Pill tone={floor.isActive ? tones.available : tones.closed}>
                {floor.isActive ? t.common.active : t.common.inactive}
              </Pill>
              <Button
                size="sm"
                variant="ghost"
                onClick={() => openDialog(floor)}
                aria-label={`${t.common.edit}: ${floor.name}`}
              >
                <Pencil aria-hidden />
                <span className="hidden sm:inline">{t.common.edit}</span>
              </Button>
            </li>
          ))}
        </ul>
      )}

      <FloorDialog
        open={dialogOpen}
        floor={editing}
        nextOrder={nextOrder}
        isSaving={activeMutation.isPending}
        error={activeMutation.error}
        onOpenChange={setDialogOpen}
        onSubmit={handleSubmit}
      />
    </Section>
  );
}
