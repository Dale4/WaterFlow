import { ApiError, apiFetch, readErrorCode } from './client.ts'

export type NetworkRadioRow = {
  id: number
  devEui: string
  status: string
  serialNo: string | null
  locationCode: string | null
  streetAddress: string | null
  unit: string | null
  city: string | null
  state: string | null
  zip: string | null
  likelyCause: string | null
}

export type NetworkSummary = {
  radiosRegistered: number
  radiosJoined: number
  radios: NetworkRadioRow[]
}

export function getNetwork(token: string) {
  return readJson<NetworkSummary>('/network', token)
}

async function readJson<T>(path: string, token: string): Promise<T> {
  const response = await apiFetch(path, { token })
  if (!response.ok) {
    throw new ApiError(response.status, await readErrorCode(response))
  }
  return (await response.json()) as T
}
