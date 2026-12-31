import { markSessionExpired } from '../auth/session.ts'
import { ApiError, apiFetch, apiUrl, readErrorCode } from './client.ts'

export const documentCategories = [
  { id: 'BoardMeetingMinutes', slug: 'minutes', label: 'Board Meeting Minutes', groupByYear: true, blurb: 'Board meeting minutes, grouped by year.' },
  { id: 'BoardMeetingAgendas', slug: 'agendas', label: 'Board Meeting Agendas', groupByYear: true, blurb: 'Board meeting agendas, grouped by year.' },
  { id: 'AnnualShareholdersMeeting', slug: 'annual', label: "Annual Shareholders' Meeting", groupByYear: true, blurb: 'Annual shareholders meeting reports, notices, and presentations.' },
  { id: 'WaterQuality', slug: 'quality', label: 'Water Quality', groupByYear: true, blurb: 'Consumer Confidence Reports and lab reports.' },
  { id: 'SpecialProjects', slug: 'projects', label: 'Special Projects', groupByYear: false, blurb: 'Project files for the water system.' },
  { id: 'BylawsAndCompanyInfo', slug: 'bylaws', label: 'Bylaws & Company Info', groupByYear: false, blurb: 'ByLaws, maps, and company information.' },
  { id: 'Notices', slug: 'notices', label: 'Notices', groupByYear: false, blurb: 'Notices from the board.' },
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

export function categoryBySlug(slug: string | undefined) {
  return documentCategories.find((item) => item.slug === slug) ?? null
}

export function categoryLabel(id: DocumentCategory) {
  return documentCategories.find((item) => item.id === id)?.label ?? id
}

export function documentFileUrl(id: number, mode: 'inline' | 'attachment' = 'attachment') {
  return apiUrl(`/documents/${id}/file?mode=${mode}`)
}

export function fileKind(document: SiteDocument) {
  const name = document.fileName.toLowerCase()
  if (document.contentType.startsWith('image/') || /\.(png|jpe?g|gif|webp)$/.test(name)) {
    return 'Image'
  }
  if (document.contentType === 'application/pdf' || name.endsWith('.pdf')) {
    return 'PDF'
  }
  if (name.endsWith('.docx') || name.endsWith('.doc')) {
    return 'DOCX'
  }
  if (name.endsWith('.pptx') || name.endsWith('.ppt')) {
    return 'PPTX'
  }
  return 'File'
}

export function canPreview(document: SiteDocument) {
  const kind = fileKind(document)
  return kind === 'PDF' || kind === 'Image'
}

export function formatFileSize(bytes: number) {
  if (bytes < 1024) {
    return `${bytes} B`
  }
  if (bytes < 1024 * 1024) {
    return `${Math.round(bytes / 1024)} KB`
  }
  return `${(bytes / (1024 * 1024)).toFixed(1)} MB`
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
  if (response.status === 401) {
    markSessionExpired()
  }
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
