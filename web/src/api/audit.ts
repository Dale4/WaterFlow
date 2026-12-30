import { ApiError, apiFetch, readErrorCode } from './client.ts'

export type AuditEvent = {
  id: number
  occurredAt: string
  userEmail: string
  action: string
  recordType: string
  recordId: string
  recordLabel: string
  detail: string | null
  correlationId: string
}

export type AuditList = {
  items: AuditEvent[]
  users: string[]
  actions: string[]
}

export type AuditQuery = {
  user?: string
  action?: string
  from?: string
  to?: string
  recordType?: string
  recordId?: string
  accountId?: number
  serviceLocationId?: number
}

export function getAudit(token: string, query: AuditQuery = {}) {
  const params = new URLSearchParams()
  if (query.user) {
    params.set('user', query.user)
  }
  if (query.action) {
    params.set('action', query.action)
  }
  if (query.from) {
    params.set('from', query.from)
  }
  if (query.to) {
    params.set('to', query.to)
  }
  if (query.recordType) {
    params.set('recordType', query.recordType)
  }
  if (query.recordId) {
    params.set('recordId', query.recordId)
  }
  if (query.accountId) {
    params.set('accountId', String(query.accountId))
  }
  if (query.serviceLocationId) {
    params.set('serviceLocationId', String(query.serviceLocationId))
  }
  const suffix = params.size > 0 ? `?${params.toString()}` : ''
  return readJson<AuditList>(`/audit${suffix}`, token)
}

export function formatAuditWhen(value: string) {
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
