/// <reference types="vite/client" />

interface ImportMetaEnv {
  /** API address for builds where the API is on another host (set at deployment). Empty in development. */
  readonly VITE_API_BASE_URL?: string
}
