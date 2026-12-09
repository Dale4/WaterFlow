import { ApiError, apiFetch, readErrorCode } from './client.ts'

export type AccountListItem = {
  id: number
  accountNumber: string
  name: string
  mailingAddress: string | null
  mailingCity: string | null
  mailingState: string | null
  mailingZip: string | null
  status: string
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
  startAt: string
  endAt: string | null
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
  startAt: string
  endAt: string | null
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
}

export type ServiceLocationInput = Omit<ServiceLocationDetail, 'id' | 'currentAccount' | 'pastAccounts'>

const directoryErrors: Record<string, string> = {
  invalid_account: 'Account number, name, and status are required.',
  account_number_in_use: 'That account number is already used.',
  invalid_location: 'Location number, location type, and status are required.',
  location_number_in_use: 'That location number is already used.',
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

export function listAccounts(token: string, query: string) {
  return readJson<AccountListItem[]>(withQuery('/accounts', query), token)
}

export function getAccount(token: string, id: number) {
  return readJson<AccountDetail>(`/accounts/${id}`, token)
}

export function updateAccount(token: string, id: number, body: AccountInput) {
  return writeJson<AccountDetail>(`/accounts/${id}`, token, body)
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

function withQuery(path: string, query: string) {
  const term = query.trim()
  return term.length === 0 ? path : `${path}?q=${encodeURIComponent(term)}`
}

async function readJson<T>(path: string, token: string): Promise<T> {
  const response = await apiFetch(path, { token })
  if (!response.ok) {
    throw new ApiError(response.status, await readErrorCode(response))
  }
  return (await response.json()) as T
}

async function writeJson<T>(path: string, token: string, body: unknown): Promise<T> {
  const response = await apiFetch(path, { method: 'PUT', token, body })
  if (!response.ok) {
    throw new ApiError(response.status, await readErrorCode(response))
  }
  return (await response.json()) as T
}
