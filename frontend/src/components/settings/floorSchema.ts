import { z } from 'zod';
import type { Messages } from '@/i18n/messages';
import { fmt } from '@/i18n/messages';

// Max lengths mirror the database column sizes (ParksolOccupancyDbContext).
export function makeFloorSchema(t: Messages) {
  const v = t.settings.validation;
  return z.object({
    code: z.string().trim().min(1, v.required).max(64, fmt(v.max, { n: 64 })),
    name: z.string().trim().min(1, v.required).max(200, fmt(v.max, { n: 200 })),
    displayOrder: z
      .number({ error: v.order })
      .int(v.order)
      .min(0, v.order),
    description: z.string().trim().max(1000, fmt(v.max, { n: 1000 })),
    isActive: z.boolean(),
  });
}

export type FloorFormValues = z.infer<ReturnType<typeof makeFloorSchema>>;

export function makeProjectSchema(t: Messages) {
  const v = t.settings.validation;
  return z.object({
    code: z.string().trim().min(1, v.required).max(64, fmt(v.max, { n: 64 })),
    name: z.string().trim().min(1, v.required).max(200, fmt(v.max, { n: 200 })),
  });
}

export type ProjectFormValues = z.infer<ReturnType<typeof makeProjectSchema>>;
