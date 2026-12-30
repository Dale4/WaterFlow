import { ApiError, apiFetch, readErrorCode } from './client.ts'

export type AccountListLocation = {
  serviceLocationId: number
  locationCode: string
  streetAddress: string | null
  unit: string | null
  city: string | null
  state: string | null
  zip: string | null
  locationType: string
  meterSerial: string | null
}

export type AccountListItem = {
  id: number
  accountNumber: string
  name: string
  mailingAddress: string | null
  mailingCity: string | null
  mailingState: string | null
  mailingZip: string | null
  status: string
  currentLocations: AccountListLocation[]
}

export type AccountParty = {
  accountId: number
  accountNumber: string
  name: string
}

export type AccountLocationLink = {
  serviceLocationId: number
  locationCode: string
  streetAddress: string | null
  unit: string | null
  city: string | null
  state: string | null
  zip: string | null
  status: string
  startDate: string
  endDate: string | null
  startReading: number | null
  endReading: number | null
  previousAccount: AccountParty | null
  nextAccount: AccountParty | null
}

export type AccountDetail = {
  id: number
  accountNumber: string
  name: string
  accountType: string | null
  mailingAddress: string | null
  mailingCity: string | null
  mailingState: string | null
  mailingZip: string | null
  phone: string | null
  email: string | null
  billingPreference: string | null
  status: string
  openedDate: string | null
  closedDate: string | null
  locations: AccountLocationLink[]
}

export type AccountInput = Omit<AccountDetail, 'id' | 'locations'>

export type MeterListItem = {
  id: number
  serialNo: string
  make: string
  model: string | null
  size: string | null
  status: string
  serviceLocationId: number | null
  locationCode: string | null
  streetAddress: string | null
  unit: string | null
  city: string | null
  state: string | null
  zip: string | null
}

export type ServiceLocationListItem = {
  id: number
  locationCode: string
  streetAddress: string | null
  unit: string | null
  city: string | null
  state: string | null
  zip: string | null
  status: string
  accountId: number | null
  accountNumber: string | null
  accountName: string | null
}

export type AccountServiceLink = {
  accountId: number
  accountNumber: string
  name: string
  startDate: string
  endDate: string | null
  startReading: number | null
  endReading: number | null
}

export type MeterInstallationHistory = {
  id: number
  meterId: number
  serialNo: string
  startAt: string
  endAt: string | null
  installReading: number | null
  finalReading: number | null
}

export type ServiceLocationDetail = {
  id: number
  locationCode: string
  locationType: string
  status: string
  streetAddress: string | null
  unit: string | null
  city: string | null
  state: string | null
  zip: string | null
  apn: string | null
  route: string | null
  currentAccount: AccountServiceLink | null
  pastAccounts: AccountServiceLink[]
  meterInstallations: MeterInstallationHistory[]
}

export type ServiceLocationInput = Omit<
  ServiceLocationDetail,
  'id' | 'currentAccount' | 'pastAccounts' | 'meterInstallations'
>

export type ServiceAction = 'transfer' | 'start' | 'stop'

export type NewAccountInput = {
  accountNumber: string
  name: string
  mailingAddress: string | null
  mailingCity: string | null
  mailingState: string | null
  mailingZip: string | null
  phone: string | null
  email: string | null
}

export type ServiceChangeInput = {
  serviceLocationId: number
  action: ServiceAction
  accountId: number | null
  newAccount: NewAccountInput | null
  moveDate: string
  reading: number
}

export type ServiceParty = {
  accountId: number
  accountNumber: string
  name: string
  at: string
  reading: number
}

export type ServiceChangeResponse = {
  serviceLocationId: number
  locationCode: string
  action: ServiceAction
  previous: ServiceParty | null
  current: ServiceParty | null
}

const directoryErrors: Record<string, string> = {
  invalid_account: 'Account number, name, and status are required.',
  account_number_in_use: 'That account number is already used.',
  account_required: 'Choose an account, or create a new one.',
  account_choice: 'Choose an existing account or create a new one.',
  account_not_found: 'That account was not found.',
  same_account: 'That account already pays for this location.',
  invalid_location: 'Location number, location type, and status are required.',
  location_number_in_use: 'That location number is already used.',
  no_current_service: 'No account pays for this location, so it cannot be transferred or stopped.',
  service_already_open: 'An account already pays for this location. Transfer or stop that service first.',
  move_date_required: 'Enter the date.',
  move_before_start: 'That date is before the current service started.',
  move_before_end: 'That date is before the previous service ended.',
  reading_required: 'Enter the meter reading.',
  invalid_action: 'Choose transfer, start, or stop.',
  service_conflict: 'This location changed while the service was being saved. Reload it and try again.',
  tenant_required: 'Sign in to a water system first.',
}

export function directoryErrorMessage(error: unknown, notFound: string) {
  if (!(error instanceof ApiError)) {
    return 'The API did not respond.'
  }
  if (error.status === 401) {
    return 'Sign in again to continue.'
  }
  if (error.status === 404) {
    return notFound
  }
  if (error.status === 403) {
    return 'This sign-in cannot do that.'
  }
  return directoryErrors[error.code] ?? 'The API did not respond.'
}

export function emptyToNull(value: string) {
  const trimmed = value.trim()
  return trimmed.length === 0 ? null : trimmed
}

export function formatAddress(
  street: string | null,
  unit: string | null,
  city: string | null,
  state: string | null,
  zip: string | null,
) {
  const streetLine = [street, unit]
    .map((part) => part?.trim() ?? '')
    .filter((part) => part.length > 0)
    .join(' ')
  const region = [state, zip]
    .map((part) => part?.trim() ?? '')
    .filter((part) => part.length > 0)
    .join(' ')
  const cityText = city?.trim() ?? ''
  const text = [streetLine, cityText, region].filter((part) => part.length > 0).join(', ')
  return text.length > 0 ? text : '—'
}

export function formatWhen(value: string | null | undefined) {
  if (!value) {
    return '—'
  }
  return value.slice(0, 10)
}

export function formatReading(value: number | null | undefined) {
  return value == null ? '—' : String(value)
}

export function listAccounts(token: string, query: string, status = '') {
  return readJson<AccountListItem[]>(accountsQuery(query, status), token)
}

export function createAccount(token: string, body: AccountInput) {
  return sendJson<AccountDetail>('/accounts', token, 'POST', body)
}

export function getAccount(token: string, id: number) {
  return readJson<AccountDetail>(`/accounts/${id}`, token)
}

export function updateAccount(token: string, id: number, body: AccountInput) {
  return writeJson<AccountDetail>(`/accounts/${id}`, token, body)
}

export function listMeters(token: string, query: string) {
  return readJson<MeterListItem[]>(withQuery('/meters', query), token)
}

export function listServiceLocations(token: string, query: string) {
  return readJson<ServiceLocationListItem[]>(withQuery('/service-locations', query), token)
}

export function getServiceLocation(token: string, id: number) {
  return readJson<ServiceLocationDetail>(`/service-locations/${id}`, token)
}

export function updateServiceLocation(token: string, id: number, body: ServiceLocationInput) {
  return writeJson<ServiceLocationDetail>(`/service-locations/${id}`, token, body)
}

export function createServiceLocation(token: string, body: ServiceLocationInput) {
  return sendJson<ServiceLocationDetail>('/service-locations', token, 'POST', body)
}

export function changeService(token: string, body: ServiceChangeInput) {
  return sendJson<ServiceChangeResponse>('/service-changes', token, 'POST', body)
}

function withQuery(path: string, query: string) {
  const term = query.trim()
  return term.length === 0 ? path : `${path}?q=${encodeURIComponent(term)}`
}

function accountsQuery(query: string, status: string) {
  const params = new URLSearchParams()
  const term = query.trim()
  if (term.length > 0) {
    params.set('q', term)
  }
  const filter = status.trim()
  if (filter.length > 0 && filter.toLowerCase() !== 'all') {
    params.set('status', filter)
  }
  const encoded = params.toString()
  return encoded.length === 0 ? '/accounts' : `/accounts?${encoded}`
}

async function readJson<T>(path: string, token: string): Promise<T> {
  const response = await apiFetch(path, { token })
  if (!response.ok) {
    throw new ApiError(response.status, await readErrorCode(response))
  }
  return (await response.json()) as T
}

function writeJson<T>(path: string, token: string, body: unknown): Promise<T> {
  return sendJson<T>(path, token, 'PUT', body)
}

async function sendJson<T>(path: string, token: string, method: 'POST' | 'PUT', body: unknown): Promise<T> {
  const response = await apiFetch(path, { method, token, body })
  if (!response.ok) {
    throw new ApiError(response.status, await readErrorCode(response))
  }
  return (await response.json()) as T
}
