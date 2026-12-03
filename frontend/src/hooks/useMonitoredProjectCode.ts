import { useEffect, useState } from 'react';
import {
  resolveConfiguredProjectCode,
  setStoredProjectCode,
  subscribeProjectCode,
} from '@/lib/projectSelection';

export function useMonitoredProjectCode() {
  const [code, setCode] = useState<string | null>(() => resolveConfiguredProjectCode());

  useEffect(() => subscribeProjectCode(() => setCode(resolveConfiguredProjectCode())), []);

  return {
    code,
    choose: (next: string) => {
      setStoredProjectCode(next);
      setCode(next.trim());
    },
  };
}
