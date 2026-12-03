import { useEffect, useMemo } from 'react';
import { Controller, useForm } from 'react-hook-form';
import { zodResolver } from '@hookform/resolvers/zod';
import { Button } from '@/components/ui/button';
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { Switch } from '@/components/ui/switch';
import { ErrorAlert } from '@/components/common/ErrorAlert';
import { useLanguage } from '@/i18n/LanguageProvider';
import type { FloorItem } from '@/services/types';
import { FormField } from './FormField';
import { makeFloorSchema, type FloorFormValues } from './floorSchema';

interface Props {
  open: boolean;
  floor: FloorItem | null; // null = create
  nextOrder: number;
  isSaving: boolean;
  error: unknown;
  onOpenChange: (open: boolean) => void;
  onSubmit: (values: FloorFormValues) => void;
}

export function FloorDialog({ open, floor, nextOrder, isSaving, error, onOpenChange, onSubmit }: Props) {
  const { t, dir } = useLanguage();
  const schema = useMemo(() => makeFloorSchema(t), [t]);
  const {
    register,
    control,
    handleSubmit,
    reset,
    formState: { errors },
  } = useForm<FloorFormValues>({ resolver: zodResolver(schema) });

  useEffect(() => {
    if (!open) return;
    reset({
      code: floor?.code ?? '',
      name: floor?.name ?? '',
      displayOrder: floor?.displayOrder ?? nextOrder,
      description: floor?.description ?? '',
      isActive: floor?.isActive ?? true,
    });
  }, [open, floor, nextOrder, reset]);

  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent dir={dir} className="sm:max-w-lg">
        <form onSubmit={handleSubmit(onSubmit)} className="space-y-5" noValidate>
          <DialogHeader>
            <DialogTitle className="text-lg">{floor ? t.settings.floorEdit : t.settings.floorAdd}</DialogTitle>
            <DialogDescription>{t.settings.floorFormHint}</DialogDescription>
          </DialogHeader>

          <div className="grid gap-4 sm:grid-cols-[minmax(0,1fr)_8rem]">
            <FormField id="floor-name" label={t.settings.floorName} error={errors.name?.message}>
              <Input id="floor-name" dir="auto" autoComplete="off" {...register('name')} />
            </FormField>
            <FormField id="floor-order" label={t.settings.floorOrder} error={errors.displayOrder?.message}>
              <Input
                id="floor-order"
                type="number"
                min={0}
                step={1}
                dir="ltr"
                {...register('displayOrder', { valueAsNumber: true })}
              />
            </FormField>
          </div>
          <FormField id="floor-code" label={t.settings.floorCode} error={errors.code?.message}>
            <Input id="floor-code" dir="ltr" autoComplete="off" {...register('code')} />
          </FormField>
          <FormField id="floor-description" label={t.settings.floorDescription} error={errors.description?.message}>
            <Input id="floor-description" dir="auto" autoComplete="off" {...register('description')} />
          </FormField>
          <Controller
            control={control}
            name="isActive"
            render={({ field }) => (
              <div className="flex items-center justify-between rounded-lg border px-3 py-2.5">
                <Label htmlFor="floor-active" className="font-medium">
                  {t.settings.floorActive}
                </Label>
                <Switch id="floor-active" checked={field.value} onCheckedChange={field.onChange} dir={dir} />
              </div>
            )}
          />

          {error ? <ErrorAlert error={error} /> : null}

          <DialogFooter className="gap-2 sm:justify-start">
            <Button type="submit" disabled={isSaving}>
              {t.common.save}
            </Button>
            <Button type="button" variant="outline" onClick={() => onOpenChange(false)}>
              {t.common.cancel}
            </Button>
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  );
}
