// Every call to the API goes through here: it adds the session token and turns error answers into ApiError.

export const TOKEN_KEY = 'horizonte.token.v1'

export const getToken = () => localStorage.getItem(TOKEN_KEY)

export function setToken(token: string | null) {
  if (token) localStorage.setItem(TOKEN_KEY, token)
  else localStorage.removeItem(TOKEN_KEY)
}

const UNREACHABLE = 'No se pudo conectar con el servidor. Inténtalo de nuevo.'

export class ApiError extends Error {
  status: number
  fieldErrors: Record<string, string[]>

  constructor(status: number, message: string, fieldErrors: Record<string, string[]> = {}) {
    super(message)
    this.status = status
    this.fieldErrors = fieldErrors
  }
}

// App.tsx registers here what to do when the API says the session is no longer valid.
let onSessionExpired = () => {}

export function setSessionExpiredHandler(handler: () => void) {
  onSessionExpired = handler
}

async function request<T>(method: string, path: string, body?: unknown): Promise<T> {
  const token = getToken()
  const headers: Record<string, string> = {}
  if (token) headers.Authorization = `Bearer ${token}`
  if (body !== undefined) headers['Content-Type'] = 'application/json'

  let response: Response
  try {
    response = await fetch(`/api${path}`, { method, headers, body: body === undefined ? undefined : JSON.stringify(body) })
  } catch {
    throw new ApiError(0, UNREACHABLE)
  }

  if (response.ok) return (response.status === 204 ? undefined : await response.json()) as T

  // 502, 503 and 504 come from nginx when the API is down, so there is no ProblemDetails to read.
  if (response.status >= 502 && response.status <= 504) throw new ApiError(response.status, UNREACHABLE)

  // Every error of the API has the same shape (ProblemDetails): "title", "detail" and, for a 400, "errors" by field.
  const problem = await response.json().catch(() => ({}))
  if (response.status === 401 && token) onSessionExpired()
  throw new ApiError(response.status, problem.detail ?? problem.title ?? 'No se pudo completar la operación.', problem.errors)
}

export const api = {
  get: <T>(path: string) => request<T>('GET', path),
  post: <T = void>(path: string, body?: unknown) => request<T>('POST', path, body),
  put: <T = void>(path: string, body: unknown) => request<T>('PUT', path, body),
  delete: (path: string) => request<void>('DELETE', path),
}

export const errorMessage = (error: unknown) => (error instanceof ApiError ? error.message : 'Ocurrió un error inesperado.')

// What a form shows after a failed save: the errors of each field and a general message.
export type FormErrors = { fields: Record<string, string[]>; message?: string }

export const noErrors: FormErrors = { fields: {} }

export function toFormErrors(error: unknown): FormErrors {
  if (!(error instanceof ApiError)) return { fields: {}, message: errorMessage(error) }

  const hasFieldErrors = Object.keys(error.fieldErrors).length > 0
  return { fields: error.fieldErrors, message: hasFieldErrors ? 'Revisa los campos marcados.' : error.message }
}
