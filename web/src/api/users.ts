import { ApiError, apiFetch, readErrorCode } from './client.ts'

export type TenantUser = {
  id: string
  email: string
  role: string
  lastSignedInAt: string | null
  status: string
}

export function listTenantUsers(token: string) {
  return readJson<TenantUser[]>('/auth/users', token)
}

export async function createTenantUser(token: string, email: string, password: string, role: string) {
  const response = await apiFetch('/auth/users', {
    method: 'POST',
    token,
    body: { email, password, role },
  })
  if (!response.ok) {
    throw new ApiError(response.status, await readErrorCode(response))
  }
}

export async function setTenantUserPassword(token: string, userId: string, newPassword: string) {
  const response = await apiFetch(`/auth/users/${userId}/password`, {
    method: 'POST',
    token,
    body: { newPassword },
  })
  if (!response.ok) {
    throw new ApiError(response.status, await readErrorCode(response))
  }
}

export function formatSignIn(value: string | null | undefined) {
  if (!value) {
    return '—'
  }
  const date = new Date(value)
  if (Number.isNaN(date.getTime())) {
    return value
  }
  return `${date.toLocaleString('en-US', {
    timeZone: 'America/Los_Angeles',
    month: 'short',
    day: 'numeric',
    year: 'numeric',
    hour: 'numeric',
    minute: '2-digit',
  })} PT`
}

async function readJson<T>(path: string, token: string): Promise<T> {
  const response = await apiFetch(path, { token })
  if (!response.ok) {
    throw new ApiError(response.status, await readErrorCode(response))
  }
  return (await response.json()) as T
}
