import { ApiError, apiFetch, readErrorCode } from './client.ts'

export type DashboardAttentionItem = {
  serviceLocationId: number
  locationCode: string
  streetAddress: string | null
  unit: string | null
  city: string | null
  state: string | null
  zip: string | null
  kind: string
  tag: string
  detail: string
}

export type DashboardDayCount = {
  date: string
  count: number
}

export type DashboardSummary = {
  today: string
  readingsReceivedToday: number
  installedMeters: number
  lorawanToday: number
  otherToday: number
  metersNotReporting: number
  leakAlerts: number
  attention: DashboardAttentionItem[]
  days: DashboardDayCount[]
}

export function getDashboard(token: string) {
  return readJson<DashboardSummary>('/dashboard', token)
}

async function readJson<T>(path: string, token: string): Promise<T> {
  const response = await apiFetch(path, { token })
  if (!response.ok) {
    throw new ApiError(response.status, await readErrorCode(response))
  }
  return (await response.json()) as T
}
