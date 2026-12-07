import type { FieldErrors, Item, ItemRequest, Rule, RuleRequest, Send } from './types'

/**
 * Thrown for any non-2xx response. For a 400 ValidationProblem, fieldErrors holds the API's
 * per-field messages so a form can show each one next to its input.
 */
export class ApiError extends Error {
  readonly status: number
  readonly fieldErrors: FieldErrors

  constructor(status: number, message: string, fieldErrors: FieldErrors = {}) {
    super(message)
    this.name = 'ApiError'
    this.status = status
    this.fieldErrors = fieldErrors
  }
}

interface ProblemDetails {
  title?: string
  detail?: string
  errors?: FieldErrors
}

async function request<T>(path: string, init: RequestInit = {}): Promise<T> {
  let response: Response
  try {
    response = await fetch(path, {
      ...init,
      headers: {
        Accept: 'application/json',
        ...(init.body ? { 'Content-Type': 'application/json' } : {}),
        ...init.headers,
      },
    })
  } catch {
    throw new ApiError(0, 'Could not reach the API. Is it running on http://localhost:5203?')
  }

  if (!response.ok) {
    // Errors are ProblemDetails JSON. Fall back to the status code if the body is something else
    // (for example the Vite proxy's plain-text error when the API is not running).
    const problem = (await response.json().catch(() => null)) as ProblemDetails | null
    const message = problem?.detail ?? problem?.title ?? `Request failed with status ${response.status}.`
    throw new ApiError(response.status, message, problem?.errors ?? {})
  }

  // 204 No Content (a delete) has no body to parse.
  return response.status === 204 ? (undefined as T) : ((await response.json()) as T)
}

export const api = {
  listRules: () => request<Rule[]>('/api/rules'),

  createRule: (rule: RuleRequest) =>
    request<Rule>('/api/rules', { method: 'POST', body: JSON.stringify(rule) }),

  deleteRule: (id: string) => request<void>(`/api/rules/${id}`, { method: 'DELETE' }),

  listItems: () => request<Item[]>('/api/items'),

  createItem: (item: ItemRequest) =>
    request<Item>('/api/items', { method: 'POST', body: JSON.stringify(item) }),

  deleteItem: (id: string) => request<void>(`/api/items/${id}`, { method: 'DELETE' }),

  listSends: (limit = 100) => request<Send[]>(`/api/sends?limit=${limit}`),
}
