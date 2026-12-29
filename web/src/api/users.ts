import { ApiError, apiFetch, readErrorCode } from './client.ts'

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
