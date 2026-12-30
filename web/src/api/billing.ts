import { ApiError, apiFetch, readErrorCode } from './client.ts'

export type BillingCycle = {
  name: string
  readWindow: string
  readingsReady: string
  status: string
  invoices: string | null
}

export type BillingRate = {
  item: string
  amount: string | null
  effective: string | null
}

export function getBillingCycles(token: string) {
  return readJson<BillingCycle[]>('/billing/cycles', token)
}

export function getBillingRates(token: string) {
  return readJson<BillingRate[]>('/billing/rates', token)
}

export function getBillingInvoices(token: string) {
  return readJson<unknown[]>('/billing/invoices', token)
}

export function getBillingPayments(token: string) {
  return readJson<unknown[]>('/billing/payments', token)
}

export function getBillingDelinquencies(token: string) {
  return readJson<unknown[]>('/billing/delinquencies', token)
}

async function readJson<T>(path: string, token: string): Promise<T> {
  const response = await apiFetch(path, { token })
  if (!response.ok) {
    throw new ApiError(response.status, await readErrorCode(response))
  }
  return (await response.json()) as T
}
