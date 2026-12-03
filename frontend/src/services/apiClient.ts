import type { ProblemDetails } from './types';

/**
 * Single error type for every failed backend call.
 * `kind` lets the UI show a localized message without parsing English backend text.
 */
export type ApiErrorKind =
  | 'network' // server unreachable / offline
  | 'unauthorized' // 401 - admin key missing/wrong at the proxy
  | 'adminNotConfigured' // 503 - backend has no AdminAuth:ApiKey
  | 'notFound'
  | 'conflict'
  | 'validation'
  | 'upstream' // 502/504 - Parksol unreachable from backend
  | 'server'
  | 'unknown';

export class ApiError extends Error {
  readonly kind: ApiErrorKind;
  readonly status: number | null;
  /** Backend-provided detail (English, technical). Safe to show as secondary text. */
  readonly detail: string | null;

  constructor(kind: ApiErrorKind, status: number | null, message: string, detail: string | null) {
    super(message);
    this.name = 'ApiError';
    this.kind = kind;
    this.status = status;
    this.detail = detail;
  }
}

function kindFromStatus(status: number): ApiErrorKind {
  switch (status) {
    case 400:
    case 422:
      return 'validation';
    case 401:
    case 403:
      return 'unauthorized';
    case 404:
      return 'notFound';
    case 409:
      return 'conflict';
    case 502:
    case 504:
      return 'upstream';
    case 503:
      return 'adminNotConfigured';
    default:
      return status >= 500 ? 'server' : 'unknown';
  }
}

async function readProblem(response: Response): Promise<ProblemDetails | null> {
  try {
    return (await response.json()) as ProblemDetails;
  } catch {
    return null;
  }
}

export async function request<T>(
  path: string,
  options: { method?: string; body?: unknown; signal?: AbortSignal } = {},
): Promise<T> {
  let response: Response;
  try {
    response = await fetch(path, {
      method: options.method ?? 'GET',
      headers: {
        Accept: 'application/json',
        ...(options.body !== undefined ? { 'Content-Type': 'application/json' } : {}),
      },
      body: options.body !== undefined ? JSON.stringify(options.body) : undefined,
      signal: options.signal,
    });
  } catch (error) {
    if (error instanceof DOMException && error.name === 'AbortError') throw error;
    throw new ApiError('network', null, 'Network error', null);
  }

  if (!response.ok) {
    const problem = await readProblem(response);
    throw new ApiError(
      kindFromStatus(response.status),
      response.status,
      problem?.title ?? response.statusText,
      problem?.detail ?? null,
    );
  }

  if (response.status === 204) return undefined as T;
  return (await response.json()) as T;
}
