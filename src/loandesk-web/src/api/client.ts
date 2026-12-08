// One place for all calls to the API: adds the access token, sends and reads JSON,
// and turns error responses (RFC 7807 ProblemDetails) into an ApiError.

const baseUrl: string = import.meta.env.VITE_API_BASE_URL ?? ''

/** Field name (as the API names it, e.g. "Email") to its messages. "" holds general errors. */
export type FieldErrors = Record<string, string[]>

export class ApiError extends Error {
  readonly status: number
  readonly fieldErrors: FieldErrors

  constructor(status: number, title: string, fieldErrors: FieldErrors = {}) {
    super(title)
    this.status = status
    this.fieldErrors = fieldErrors
  }

  /** Messages for one field, matching the API's field name case-insensitively. */
  errorsFor(field: string): string[] {
    // Validation keys are "RequestedAmount"; JSON format errors are "$.requestedAmount".
    const normalise = (name: string) => name.replace(/^\$\./, '').toLowerCase()
    const key = Object.keys(this.fieldErrors).find((k) => normalise(k) === normalise(field))
    return key ? this.fieldErrors[key] : []
  }

  /** Every message, for showing at the top of a form. */
  allMessages(): string[] {
    const fieldMessages = Object.values(this.fieldErrors).flat()
    return fieldMessages.length > 0 ? fieldMessages : [this.message]
  }
}

let accessToken: string | null = null
let onUnauthorized: (() => void) | null = null

/** Set by the AuthProvider: the token sent with every request. */
export function setAccessToken(token: string | null): void {
  accessToken = token
}

/** Set by the AuthProvider: what to do when the API answers 401 to a logged-in request. */
export function setUnauthorizedHandler(handler: (() => void) | null): void {
  onUnauthorized = handler
}

interface RequestOptions {
  method?: 'GET' | 'POST' | 'PUT' | 'DELETE'
  body?: unknown
  signal?: AbortSignal
}

export async function apiRequest<T>(path: string, options: RequestOptions = {}): Promise<T> {
  const response = await send(path, options)
  if (response.status === 204 || response.headers.get('Content-Length') === '0') {
    return undefined as T
  }
  const text = await response.text()
  return (text ? JSON.parse(text) : undefined) as T
}

/** A file download: the API needs the token, so a plain link cannot be used. */
export async function apiDownload(path: string): Promise<{ blob: Blob; fileName: string }> {
  const response = await send(path, {})
  return { blob: await response.blob(), fileName: fileNameFrom(response.headers.get('Content-Disposition')) }
}

async function send(path: string, options: RequestOptions): Promise<Response> {
  const headers: Record<string, string> = { Accept: 'application/json' }
  const isForm = options.body instanceof FormData
  // For FormData the browser sets multipart/form-data with the boundary itself.
  if (options.body !== undefined && !isForm) headers['Content-Type'] = 'application/json'
  if (accessToken) headers.Authorization = `Bearer ${accessToken}`

  const response = await fetch(`${baseUrl}${path}`, {
    method: options.method ?? 'GET',
    headers,
    body: options.body === undefined ? undefined : isForm ? (options.body as FormData) : JSON.stringify(options.body),
    signal: options.signal,
  })

  if (response.status === 401 && accessToken && onUnauthorized) {
    // The token expired or was rejected: end the session instead of showing a broken page.
    onUnauthorized()
  }
  if (!response.ok) {
    throw await toApiError(response)
  }
  return response
}

/** Reads the file name from Content-Disposition, preferring the UTF-8 form (filename*=). */
export function fileNameFrom(header: string | null): string {
  if (!header) return 'document.pdf'
  const utf8 = /filename\*=UTF-8''([^;]+)/i.exec(header)
  if (utf8) return decodeURIComponent(utf8[1])
  const plain = /filename="?([^";]+)"?/i.exec(header)
  return plain ? plain[1] : 'document.pdf'
}

async function toApiError(response: Response): Promise<ApiError> {
  const fallback = defaultMessage(response.status)
  try {
    const problem = (await response.json()) as { title?: string; errors?: FieldErrors }
    return new ApiError(response.status, problem.title ?? fallback, problem.errors ?? {})
  } catch {
    return new ApiError(response.status, fallback)
  }
}

function defaultMessage(status: number): string {
  switch (status) {
    case 401: return 'Please log in again.'
    case 403: return 'Access denied.'
    case 404: return 'Not found.'
    default: return 'Something went wrong. Please try again.'
  }
}
