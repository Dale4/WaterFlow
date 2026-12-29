import { ApiError, apiFetch, apiUrl, readErrorCode } from './client.ts'

export const documentCategories = [
  { id: 'BoardMeetingMinutes', label: 'Board Meeting Minutes', groupByYear: true },
  { id: 'BoardMeetingAgendas', label: 'Board Meeting Agendas', groupByYear: true },
  { id: 'AnnualShareholdersMeeting', label: "Annual Shareholders' Meeting", groupByYear: false },
  { id: 'WaterQuality', label: 'Water Quality', groupByYear: false },
  { id: 'SpecialProjects', label: 'Special Projects', groupByYear: false },
  { id: 'BylawsAndCompanyInfo', label: 'Bylaws & Company Info', groupByYear: false },
  { id: 'Notices', label: 'Notices', groupByYear: false },
] as const

export type DocumentCategory = (typeof documentCategories)[number]['id']

export type SiteDocument = {
  id: number
  category: DocumentCategory
  title: string
  documentDate: string
  fileName: string
  contentType: string
  sizeBytes: number
}

const errorText: Record<string, string> = {
  title_required: 'Enter a title.',
  title_too_long: 'That title is too long.',
  invalid_category: 'Choose a category.',
  invalid_document_date: 'Enter a document date.',
  file_required: 'Choose a file.',
  file_too_large: 'That file is larger than 20 MB.',
  invalid_file_type: 'Use a PDF, Office document, image, or text file.',
  tenant_required: 'Open this page on a water-system site.',
  request_failed: 'The API did not respond.',
}

export function documentErrorMessage(caught: unknown) {
  if (caught instanceof ApiError) {
    return errorText[caught.code] ?? 'The document request failed.'
  }
  return errorText.request_failed
}

export function documentFileUrl(id: number) {
  return apiUrl(`/documents/${id}/file`)
}

export async function listDocuments(): Promise<SiteDocument[]> {
  const response = await apiFetch('/documents')
  if (!response.ok) {
    throw new ApiError(response.status, await readErrorCode(response))
  }
  return (await response.json()) as SiteDocument[]
}

export async function uploadDocument(
  token: string,
  input: { title: string; category: DocumentCategory; documentDate: string; file: File },
): Promise<SiteDocument> {
  const body = new FormData()
  body.append('title', input.title)
  body.append('category', input.category)
  body.append('documentDate', input.documentDate)
  body.append('file', input.file, input.file.name)

  const response = await fetch(apiUrl('/documents'), {
    method: 'POST',
    headers: { Authorization: `Bearer ${token}` },
    body,
    cache: 'no-store',
  })
  if (!response.ok) {
    throw new ApiError(response.status, await readErrorCode(response))
  }
  return (await response.json()) as SiteDocument
}

export async function deleteDocument(token: string, id: number) {
  const response = await apiFetch(`/documents/${id}`, { method: 'DELETE', token })
  if (!response.ok) {
    throw new ApiError(response.status, await readErrorCode(response))
  }
}
