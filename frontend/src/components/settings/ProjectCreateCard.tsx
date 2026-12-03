import { useMemo } from 'react';
import { useForm } from 'react-hook-form';
import { zodResolver } from '@hookform/resolvers/zod';
import { Building2 } from 'lucide-react';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { ErrorAlert } from '@/components/common/ErrorAlert';
import { Section } from '@/components/common/Section';
import { useLanguage } from '@/i18n/LanguageProvider';
import { FormField } from './FormField';
import { makeProjectSchema, type ProjectFormValues } from './floorSchema';

interface Props {
  defaultCode: string;
  isSaving: boolean;
  error: unknown;
  onSubmit: (values: ProjectFormValues) => void;
}

/** Shown only when the monitored project does not exist yet. */
export function ProjectCreateCard({ defaultCode, isSaving, error, onSubmit }: Props) {
  const { t } = useLanguage();
  const schema = useMemo(() => makeProjectSchema(t), [t]);
  const {
    register,
    handleSubmit,
    formState: { errors },
  } = useForm<ProjectFormValues>({ resolver: zodResolver(schema), defaultValues: { code: defaultCode, name: '' } });

  return (
    <Section title={t.settings.projectTitle} subtitle={t.settings.projectCreateIntro} icon={Building2}>
      <form onSubmit={handleSubmit(onSubmit)} className="space-y-4" noValidate>
        <div className="grid gap-4 sm:grid-cols-2">
          <FormField id="project-code" label={t.settings.projectCode} error={errors.code?.message}>
            <Input id="project-code" dir="ltr" autoComplete="off" {...register('code')} />
          </FormField>
          <FormField id="project-name" label={t.settings.projectName} error={errors.name?.message}>
            <Input id="project-name" dir="auto" autoComplete="off" {...register('name')} />
          </FormField>
        </div>
        {error ? <ErrorAlert error={error} /> : null}
        <Button type="submit" disabled={isSaving}>
          {t.settings.projectCreate}
        </Button>
      </form>
    </Section>
  );
}
