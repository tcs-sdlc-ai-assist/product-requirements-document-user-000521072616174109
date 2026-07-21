export interface AppEnvironment {
  readonly production: boolean;
  /**
   * Empty means the current browser origin. Values must be origins only and never
   * contain /api because API clients add the versioned path themselves.
   */
  readonly apiOrigin: string;
}

/** The Angular development proxy forwards same-origin /api requests. */
export const environment: AppEnvironment = {
  production: false,
  apiOrigin: ''
};
