import { ApiError, apiFetch, apiUpload, readErrorCode } from './client.ts'

export type ImportKind = 'accounts' | 'service-locations' | 'meters' | 'account-services' | 'readings'

export type ImportRowError = {
  row: number
  message: string
}

export type ImportResult = {
  goodRows: number
  errorRows: number
  savedRows: number
  errors: ImportRowError[]
  newRows: number
  matchedRows: number
  conflictRows: number
}

export type ImportStatus = {
  accountCount: number
  serviceLocationCount: number
  accountServiceCount: number
  meterCount: number
  readingCount: number
}

const errorText: Record<string, string> = {
  file_required: 'Choose a CSV file.',
  file_too_large: 'That file is larger than 5 MB.',
  tenant_required: 'Sign in to a water system before importing.',
  request_failed: 'The API did not respond.',
  import_rejected: 'The import was not saved. Fix the file and upload it again.',
}

export class ImportRejectedError extends ApiError {
  readonly result: ImportResult

  constructor(status: number, result: ImportResult) {
    super(status, 'import_rejected')
    this.result = result
  }
}

export function importErrorMessage(error: unknown): string {
  if (error instanceof ApiError) {
    if (error.status === 401) {
      return 'Sign in again to import.'
    }
    if (error.status === 403) {
      return 'This sign-in cannot import data.'
    }
    return errorText[error.code] ?? 'The API did not respond.'
  }
  return 'The API did not respond.'
}

export function previewSummary(result: ImportResult) {
  const created = result.newRows === 1 ? '1 new' : `${result.newRows} new`
  const matched = result.matchedRows === 1 ? '1 matched' : `${result.matchedRows} matched`
  const conflicts = result.conflictRows === 1 ? '1 conflict' : `${result.conflictRows} conflicts`
  const otherErrors = Math.max(0, result.errorRows - result.conflictRows)
  if (otherErrors === 0) {
    return `${created}, ${matched}, ${conflicts}.`
  }
  const bad = otherErrors === 1 ? '1 has an error' : `${otherErrors} have errors`
  return `${created}, ${matched}, ${conflicts}, ${bad}.`
}

export function getImportStatus(token: string) {
  return readJson<ImportStatus>('/imports/status', token)
}

export async function previewImport(kind: ImportKind, file: File, token: string) {
  const response = await apiUpload(`/imports/${kind}/preview`, file, token)
  return readImport(response)
}

export async function commitImport(kind: ImportKind, file: File, token: string) {
  const response = await apiUpload(`/imports/${kind}`, file, token)
  return readImport(response)
}

async function readJson<T>(path: string, token: string): Promise<T> {
  const response = await apiFetch(path, { token })
  if (!response.ok) {
    throw new ApiError(response.status, await readErrorCode(response))
  }
  return (await response.json()) as T
}

async function readImport(response: Response): Promise<ImportResult> {
  let body: unknown
  try {
    body = await response.json()
  } catch {
    throw new ApiError(response.status, 'request_failed')
  }

  if (isImportResult(body)) {
    if (!response.ok) {
      throw new ImportRejectedError(response.status, body)
    }
    return body
  }

  const code =
    body && typeof body === 'object' && 'error' in body && typeof body.error === 'string'
      ? body.error
      : 'request_failed'
  throw new ApiError(response.status, code)
}

function isImportResult(body: unknown): body is ImportResult {
  if (!body || typeof body !== 'object' || !('goodRows' in body) || !('errorRows' in body) || !('errors' in body)) {
    return false
  }
  const result = body as ImportResult
  result.newRows = result.newRows ?? result.goodRows
  result.matchedRows = result.matchedRows ?? 0
  result.conflictRows = result.conflictRows ?? 0
  return true
}
