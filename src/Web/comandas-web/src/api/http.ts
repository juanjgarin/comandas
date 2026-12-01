import type { ProblemDetails } from './types'

/**
 * A failed call, carrying the service's ProblemDetails, so a screen can show the business reason ("Cannot confirm
 * an order without lines.") instead of "Error 409".
 */
export class ApiError extends Error {
  readonly problem: ProblemDetails

  constructor(problem: ProblemDetails) {
    super(problem.detail ?? problem.title)
    this.name = 'ApiError'
    this.problem = problem
  }
}

/**
 * The one place that talks HTTP. Paths are relative ("/api/orders"): in development Vite's proxy forwards them to
 * the gateway, in the container nginx does (step 5.6), so the browser always sees a single origin and needs no CORS.
 */
export async function request<T>(path: string, init: RequestInit = {}): Promise<T> {
  const response = await fetch(path, {
    ...init,
    headers: { Accept: 'application/json', ...(init.body ? { 'Content-Type': 'application/json' } : {}), ...init.headers },
  })

  if (!response.ok) {
    throw new ApiError(await readProblem(response))
  }

  // 204 No Content (commands such as confirm) has no body.
  return (response.status === 204 ? undefined : await response.json()) as T
}

export const post = <T = void>(path: string, body?: unknown) =>
  request<T>(path, { method: 'POST', body: body === undefined ? undefined : JSON.stringify(body) })

async function readProblem(response: Response): Promise<ProblemDetails> {
  const fallback: ProblemDetails = { title: response.statusText || 'Request failed', status: response.status }
  const contentType = response.headers.get('Content-Type') ?? ''
  if (!contentType.includes('json')) {
    return fallback // e.g. a 502 page from a proxy while a service is starting
  }

  return { ...fallback, ...((await response.json()) as Partial<ProblemDetails>) }
}
