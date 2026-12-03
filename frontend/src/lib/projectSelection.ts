/**
 * The product monitors exactly ONE parking project. The backend may hold several.
 *
 * Resolution order:
 *  1. Operator choice in this browser (localStorage)
 *  2. Build-time VITE_PARKING_PROJECT_CODE
 *  3. The only project, if there is exactly one
 *  4. Ambiguous — show a picker; never guess
 */

const STORAGE_KEY = 'parksol.parkingProjectCode';
const CHANGE_EVENT = 'parksol-project-code';

const rawCode: string = import.meta.env.VITE_PARKING_PROJECT_CODE ?? '';
export const CONFIGURED_PROJECT_CODE: string | null = rawCode.trim() || null;

export function getStoredProjectCode(): string | null {
  try {
    const value = localStorage.getItem(STORAGE_KEY)?.trim();
    return value || null;
  } catch {
    return null;
  }
}

export function setStoredProjectCode(code: string): void {
  try {
    localStorage.setItem(STORAGE_KEY, code.trim());
  } catch {
    /* private mode */
  }
  window.dispatchEvent(new Event(CHANGE_EVENT));
}

export function resolveConfiguredProjectCode(): string | null {
  return getStoredProjectCode() ?? CONFIGURED_PROJECT_CODE;
}

export function subscribeProjectCode(listener: () => void): () => void {
  window.addEventListener(CHANGE_EVENT, listener);
  window.addEventListener('storage', listener);
  return () => {
    window.removeEventListener(CHANGE_EVENT, listener);
    window.removeEventListener('storage', listener);
  };
}

export type ProjectSelection<T> =
  | { kind: 'selected'; project: T }
  | { kind: 'none' }
  | { kind: 'notFound'; code: string; availableCodes: string[] }
  | { kind: 'ambiguous'; availableCodes: string[] };

export function selectProject<T extends { code: string }>(
  projects: readonly T[],
  configuredCode: string | null = resolveConfiguredProjectCode(),
): ProjectSelection<T> {
  const availableCodes = projects.map((p) => p.code);

  if (configuredCode) {
    const match = projects.find(
      (p) => p.code.localeCompare(configuredCode, undefined, { sensitivity: 'accent' }) === 0,
    );
    return match ? { kind: 'selected', project: match } : { kind: 'notFound', code: configuredCode, availableCodes };
  }

  if (projects.length === 0) return { kind: 'none' };
  if (projects.length === 1) return { kind: 'selected', project: projects[0] };
  return { kind: 'ambiguous', availableCodes };
}
