export interface Notifier {
  success: (message: string) => void;
  /** Failed request (ApiError) - rendered with localized text + backend detail. */
  error: (error: unknown) => void;
  /** Failure described by plain text (e.g. a sync that ran but did not succeed). */
  failure: (message: string, detail?: string | null) => void;
}
