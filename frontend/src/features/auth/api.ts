import { apiFetch, readApiError } from '../../shared/api/client'
import type { CurrentUser } from '../../app/session'

export interface RegisterInput {
  name: string
  email: string
  password: string
  passwordConfirmation: string
}

export interface AcceptedResponse {
  message: string
}

export async function fetchCurrentUser(): Promise<CurrentUser | null> {
  const response = await apiFetch('/api/auth/me')
  if (response.status === 401) {
    return null
  }

  if (!response.ok) {
    throw await readApiError(response)
  }

  return response.json() as Promise<CurrentUser>
}

export async function registerAccount(input: RegisterInput): Promise<AcceptedResponse> {
  const response = await apiFetch('/api/auth/register', {
    method: 'POST',
    body: JSON.stringify(input),
  })
  if (!response.ok) {
    throw await readApiError(response)
  }

  return response.json() as Promise<AcceptedResponse>
}

export type LoginResult = { mfaRequired: true } | CurrentUser

export async function loginAccount(email: string, password: string): Promise<LoginResult> {
  const response = await apiFetch('/api/auth/login', {
    method: 'POST',
    body: JSON.stringify({ email, password }),
  })
  if (!response.ok) {
    throw await readApiError(response)
  }

  return response.json() as Promise<LoginResult>
}

export async function completeMfa(code: string, recovery = false): Promise<CurrentUser> {
  const response = await apiFetch(`/api/auth/mfa/login?recovery=${recovery ? 'true' : 'false'}`, {
    method: 'POST',
    body: JSON.stringify({ code }),
  })
  if (!response.ok) {
    throw await readApiError(response)
  }

  return response.json() as Promise<CurrentUser>
}

export interface MfaSetup {
  sharedKey: string
  otpAuthUri: string
}

export async function fetchMfaSetup(): Promise<MfaSetup> {
  const response = await apiFetch('/api/auth/mfa/setup')
  if (!response.ok) {
    throw await readApiError(response)
  }

  return response.json() as Promise<MfaSetup>
}

export async function disableMfa(password: string, code: string): Promise<void> {
  const response = await apiFetch('/api/auth/mfa/disable', {
    method: 'POST',
    body: JSON.stringify({ password, code }),
  })
  if (!response.ok) {
    throw await readApiError(response)
  }
}

export async function regenerateRecoveryCodes(code: string): Promise<string[]> {
  const response = await apiFetch('/api/auth/mfa/recovery-codes', {
    method: 'POST',
    body: JSON.stringify({ code }),
  })
  if (!response.ok) {
    throw await readApiError(response)
  }

  const body = await response.json() as { recoveryCodes: string[] }
  return body.recoveryCodes
}

export async function confirmMfaSetup(code: string): Promise<{ user: CurrentUser; recoveryCodes: string[] }> {
  const response = await apiFetch('/api/auth/mfa/setup', {
    method: 'POST',
    body: JSON.stringify({ code }),
  })
  if (!response.ok) {
    throw await readApiError(response)
  }

  return response.json() as Promise<{ user: CurrentUser; recoveryCodes: string[] }>
}

export async function logoutAccount(): Promise<void> {
  const response = await apiFetch('/api/auth/logout', { method: 'POST' })
  if (!response.ok && response.status !== 204) {
    throw await readApiError(response)
  }
}

export async function confirmEmail(userId: string, code: string): Promise<void> {
  const response = await apiFetch('/api/auth/confirm-email', {
    method: 'POST',
    body: JSON.stringify({ userId, code }),
  })
  if (!response.ok) {
    throw await readApiError(response)
  }
}

export async function resendConfirmation(email: string): Promise<AcceptedResponse> {
  const response = await apiFetch('/api/auth/resend-confirmation', {
    method: 'POST',
    body: JSON.stringify({ email }),
  })
  if (!response.ok) {
    throw await readApiError(response)
  }

  return response.json() as Promise<AcceptedResponse>
}

export async function forgotPassword(email: string): Promise<AcceptedResponse> {
  const response = await apiFetch('/api/auth/forgot-password', {
    method: 'POST',
    body: JSON.stringify({ email }),
  })
  if (!response.ok) {
    throw await readApiError(response)
  }

  return response.json() as Promise<AcceptedResponse>
}

export async function resetPassword(userId: string, code: string, password: string, passwordConfirmation: string): Promise<void> {
  const response = await apiFetch('/api/auth/reset-password', {
    method: 'POST',
    body: JSON.stringify({ userId, code, password, passwordConfirmation }),
  })
  if (!response.ok) {
    throw await readApiError(response)
  }
}
