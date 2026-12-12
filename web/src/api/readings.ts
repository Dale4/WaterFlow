import { ApiError, apiFetch, readErrorCode } from './client.ts'
import type { ReadingWarning } from '../pages/reading-check.ts'

export type RouteStop = {
  serviceLocationId: number
  locationCode: string
  streetAddress: string | null
  unit: string | null
  city: string | null
  state: string | null
  zip: string | null
  readSequence: number | null
  meterId: number
  serialNo: string
  meterUnit: string | null
  registerDigits: number | null
  lastRegister: number | null
  lastReadAt: string | null
  lastKind: 'reading' | 'install' | 'none'
  recentHigh: number | null
  enteredToday: { id: number; registerValue: number; status: string } | null
}

export type RouteWalk = {
  readDate: string
  route: string
  routes: string[]
  stops: RouteStop[]
}

export type ReadingListItem = {
  id: number
  meterId: number
  readAt: string
  registerValue: number
  unit: string | null
  readType: string
  status: string
  source: string
  readerNote: string | null
}

export type MeterOnLocation = {
  meterId: number
  serialNo: string
  unit: string | null
  registerDigits: number | null
  installReading: number | null
  installDate: string
  lastRegister: number | null
  lastReadAt: string | null
  lastKind: 'reading' | 'install' | 'none'
  recentHigh: number | null
}

export type LocationReadings = {
  serviceLocationId: number
  locationCode: string
  today: string
  meter: MeterOnLocation | null
  readings: ReadingListItem[]
}

export type ReadingCreated = {
  id: number
  serviceLocationId: number
  meterId: number
  readAt: string
  registerValue: number
  unit: string | null
  status: string
  source: string
  usage: number | null
  rollover: boolean
  lastRegister: number | null
  lastReadAt: string | null
  warnings: ReadingWarning[]
}

export type ReadingInput = {
  serviceLocationId: number
  readDate: string
  registerValue: number
  readerNote: string | null
  source: 'screen' | 'route'
}

const readingErrors: Record<string, string> = {
  invalid_reading: 'Enter a reading of zero or more.',
  read_date_future: 'That date is in the future.',
  meter_not_installed: 'No meter is installed at this location for that date.',
  reading_exists: 'This location already has a reading on that date.',
  tenant_required: 'Sign in to a water system first.',
}

export function readingErrorMessage(error: unknown) {
  if (!(error instanceof ApiError)) {
    return 'The API did not respond.'
  }
  if (error.status === 401) {
    return 'Sign in again to continue.'
  }
  if (error.status === 403) {
    return 'This sign-in cannot enter readings.'
  }
  if (error.status === 404) {
    return 'That service location was not found.'
  }
  return readingErrors[error.code] ?? 'The API did not respond.'
}

export function getRouteWalk(token: string, route?: string) {
  const path = route === undefined ? '/route-walk' : `/route-walk?route=${encodeURIComponent(route)}`
  return readJson<RouteWalk>(path, token)
}

export type ReadingHistoryItem = {
  id: number
  serviceLocationId: number
  locationCode: string
  streetAddress: string | null
  unit: string | null
  city: string | null
  state: string | null
  zip: string | null
  serialNo: string
  readDate: string
  registerValue: number
  registerUnit: string | null
  status: string
  readerNote: string | null
}

export function getLocationReadings(token: string, locationId: number) {
  return readJson<LocationReadings>(`/service-locations/${locationId}/readings`, token)
}

export function listReadings(token: string, query: string) {
  const term = query.trim()
  const path = term.length === 0 ? '/readings' : `/readings?q=${encodeURIComponent(term)}`
  return readJson<ReadingHistoryItem[]>(path, token)
}

export function createReading(token: string, body: ReadingInput) {
  return sendJson<ReadingCreated>('/readings', token, body)
}

async function readJson<T>(path: string, token: string): Promise<T> {
  const response = await apiFetch(path, { token })
  if (!response.ok) {
    throw new ApiError(response.status, await readErrorCode(response))
  }
  return (await response.json()) as T
}

async function sendJson<T>(path: string, token: string, body: unknown): Promise<T> {
  const response = await apiFetch(path, { method: 'POST', token, body })
  if (!response.ok) {
    throw new ApiError(response.status, await readErrorCode(response))
  }
  return (await response.json()) as T
}
