export class ApiError extends Error {
  readonly status: number
  readonly errors: Record<string, string[]>

  constructor(message: string, status: number, errors?: Record<string, string[]>) {
    super(message)
    this.status = status
    this.errors = errors ?? {}
  }
}

function readCookie(name: string): string | null {
  const prefix = `${name}=`
  const raw = document.cookie.split('; ').find((item) => item.startsWith(prefix))
  return raw ? decodeURIComponent(raw.slice(prefix.length)) : null
}

export function csrfToken(): string | null {
  return readCookie('__Host-Editalize.Csrf') ?? readCookie('Editalize.Csrf')
}

export async function ensureCsrf(): Promise<void> {
  if (csrfToken()) {
    return
  }

  await fetch('/api/auth/antiforgery', { credentials: 'include' })
}

export async function apiFetch(path: string, init: RequestInit = {}): Promise<Response> {
  const headers = new Headers(init.headers)
  const method = (init.method ?? 'GET').toUpperCase()
  if (method !== 'GET' && method !== 'HEAD') {
    await ensureCsrf()
    const token = csrfToken()
    if (token) {
      headers.set('X-XSRF-TOKEN', token)
    }
  }

  if (init.body && !headers.has('Content-Type')) {
    headers.set('Content-Type', 'application/json')
  }

  return fetch(path, { ...init, headers, credentials: 'include' })
}

export async function readApiError(response: Response): Promise<ApiError> {
  const body = await response.json().catch(() => ({}))
  const title = typeof body.title === 'string'
    ? body.title
    : typeof body.message === 'string'
      ? body.message
      : 'Não foi possível concluir.'
  const errors = body.errors && typeof body.errors === 'object' ? body.errors as Record<string, string[]> : {}
  return new ApiError(title, response.status, errors)
}

export async function getLiveHealth(): Promise<boolean> {
  const response = await fetch('/health/live')
  return response.ok
}
