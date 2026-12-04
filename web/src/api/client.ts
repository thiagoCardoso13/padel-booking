const BASE_URL = (import.meta.env.VITE_API_URL as string | undefined) ?? '/api'

/** A failed API call. `code` is the server's stable error code (SlotTaken, HoldExpired, ...). */
export class ApiError extends Error {
  status: number
  code: string | undefined
  errors: Record<string, string[]> | undefined

  constructor(status: number, message: string, code?: string, errors?: Record<string, string[]>) {
    super(message)
    this.name = 'ApiError'
    this.status = status
    this.code = code
    this.errors = errors
  }
}

// The token lives in sessionStorage: it is gone when the tab closes and never sent to other sites.
// It is readable by scripts on the page, which is why the app avoids injecting HTML (see README).
const TOKEN_KEY = 'padel.token'
type Listener = () => void
const listeners = new Set<Listener>()

export const tokenStore = {
  get: (): string | null => sessionStorage.getItem(TOKEN_KEY),
  set(token: string | null) {
    if (token) sessionStorage.setItem(TOKEN_KEY, token)
    else sessionStorage.removeItem(TOKEN_KEY)
  },
}

/** Called when the server rejects a token we sent (expired or invalid). */
export function onSessionLost(listener: Listener): () => void {
  listeners.add(listener)
  return () => listeners.delete(listener)
}

type Problem = { title?: string; detail?: string; code?: string; errors?: Record<string, string[]> }

export async function request<T>(method: 'GET' | 'POST', path: string, body?: unknown): Promise<T> {
  const token = tokenStore.get()
  const headers: Record<string, string> = { Accept: 'application/json' }
  if (body !== undefined) headers['Content-Type'] = 'application/json'
  if (token) headers.Authorization = `Bearer ${token}`

  let response: Response
  try {
    response = await fetch(`${BASE_URL}${path}`, {
      method,
      headers,
      body: body === undefined ? undefined : JSON.stringify(body),
    })
  } catch {
    throw new ApiError(0, 'Cannot reach the server. Check your connection and try again.')
  }

  if (response.ok) {
    return (response.status === 204 ? undefined : await response.json()) as T
  }

  let problem: Problem = {}
  try {
    problem = (await response.json()) as Problem
  } catch {
    // no JSON body (proxy error, rate limiter): fall back to the status
  }
  if (response.status === 401 && token) listeners.forEach((l) => l())
  throw new ApiError(
    response.status,
    problem.detail ?? problem.title ?? friendlyStatus(response.status),
    problem.code,
    problem.errors,
  )
}

function friendlyStatus(status: number): string {
  if (status === 429) return 'Too many attempts. Wait a minute and try again.'
  if (status === 401) return 'Please sign in.'
  if (status === 403) return 'You do not have access to that.'
  return `Something went wrong (${status}).`
}
