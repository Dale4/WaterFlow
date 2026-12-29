import { useEffect, useMemo, useState, type FormEvent } from 'react'
import {
  deleteDocument,
  documentCategories,
  documentErrorMessage,
  documentFileUrl,
  listDocuments,
  uploadDocument,
  type DocumentCategory,
  type SiteDocument,
} from '../api/documents.ts'
import { useAuth } from '../auth/auth-context.ts'
import { canWrite } from '../auth/roles.ts'
import { useTenant } from './useTenant.ts'

export function DocumentsPage() {
  const { session, profile } = useAuth()
  const tenant = useTenant()
  const canManage = canWrite(profile?.role)
  const [category, setCategory] = useState<DocumentCategory>('BoardMeetingMinutes')
  const [documents, setDocuments] = useState<SiteDocument[]>([])
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState<string | null>(null)
  const [reloadKey, setReloadKey] = useState(0)
  const [adding, setAdding] = useState(false)
  const [removing, setRemoving] = useState<SiteDocument | null>(null)

  useEffect(() => {
    let active = true
    setLoading(true)
    setError(null)
    void (async () => {
      try {
        const rows = await listDocuments()
        if (active) setDocuments(rows)
      } catch (caught) {
        if (active) setError(documentErrorMessage(caught))
      } finally {
        if (active) setLoading(false)
      }
    })()
    return () => {
      active = false
    }
  }, [reloadKey])

  const selected = documentCategories.find((item) => item.id === category) ?? documentCategories[0]
  const visible = useMemo(
    () => documents.filter((document) => document.category === category),
    [documents, category],
  )
  const years = useMemo(() => groupByYear(visible), [visible])

  function saved(nextCategory?: DocumentCategory) {
    setAdding(false)
    setRemoving(null)
    if (nextCategory) {
      setCategory(nextCategory)
    }
    setReloadKey((current) => current + 1)
  }

  return (
    <section className="page public-page">
      <h1>Documents</h1>
      <p className="lede">
        Board records, water-quality reports, company files, and notices for {tenant?.name ?? 'this water system'}.
      </p>
      <div className="tabs document-tabs" role="tablist" aria-label="Document categories">
        {documentCategories.map((item) => (
          <button
            key={item.id}
            type="button"
            role="tab"
            aria-selected={category === item.id}
            onClick={() => setCategory(item.id)}
          >
            {item.label}
          </button>
        ))}
      </div>
      {canManage ? (
        <div className="toolbar">
          <p className="hint">{selected.label}</p>
          <button type="button" onClick={() => setAdding(true)}>
            Add document
          </button>
        </div>
      ) : (
        <h2>{selected.label}</h2>
      )}
      {error ? (
        <p className="error" role="alert">
          {error}
        </p>
      ) : null}
      {loading ? <p className="hint">Loading…</p> : null}
      {!loading && visible.length === 0 ? <p className="hint">No documents in this category yet.</p> : null}
      {!loading && selected.groupByYear
        ? years.map((group) => (
            <section key={group.year} className="document-year">
              <h3>{group.year}</h3>
              <DocumentList documents={group.documents} canManage={canManage} onRemove={setRemoving} />
            </section>
          ))
        : null}
      {!loading && !selected.groupByYear && visible.length > 0 ? (
        <DocumentList documents={visible} canManage={canManage} onRemove={setRemoving} />
      ) : null}
      {adding && session?.token ? (
        <AddDocumentDialog
          token={session.token}
          category={category}
          onClose={() => setAdding(false)}
          onSaved={(document) => saved(document.category)}
        />
      ) : null}
      {removing && session?.token ? (
        <RemoveDocumentDialog
          token={session.token}
          document={removing}
          onClose={() => setRemoving(null)}
          onSaved={saved}
        />
      ) : null}
    </section>
  )
}

function DocumentList({
  documents,
  canManage,
  onRemove,
}: {
  documents: SiteDocument[]
  canManage: boolean
  onRemove: (document: SiteDocument) => void
}) {
  return (
    <ul className="document-list">
      {documents.map((document) => (
        <li key={document.id}>
          <div>
            <a href={documentFileUrl(document.id)}>{document.title}</a>
            <p className="hint">
              {formatDate(document.documentDate)} · {document.fileName}
            </p>
          </div>
          {canManage ? (
            <button type="button" className="danger" onClick={() => onRemove(document)}>
              Remove
            </button>
          ) : null}
        </li>
      ))}
    </ul>
  )
}

function AddDocumentDialog({
  token,
  category,
  onClose,
  onSaved,
}: {
  token: string
  category: DocumentCategory
  onClose: () => void
  onSaved: (document: SiteDocument) => void
}) {
  const [title, setTitle] = useState('')
  const [nextCategory, setNextCategory] = useState<DocumentCategory>(category)
  const [documentDate, setDocumentDate] = useState('')
  const [file, setFile] = useState<File | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [pending, setPending] = useState(false)

  async function onSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!file) {
      setError('Choose a file.')
      return
    }
    setPending(true)
    setError(null)
    try {
      const document = await uploadDocument(token, { title: title.trim(), category: nextCategory, documentDate, file })
      onSaved(document)
    } catch (caught) {
      setError(documentErrorMessage(caught))
    } finally {
      setPending(false)
    }
  }

  return (
    <div className="dialog-backdrop" role="presentation">
      <div className="dialog" role="dialog" aria-modal="true" aria-labelledby="add-document-title">
        <form onSubmit={onSubmit}>
          <h2 id="add-document-title">Add document</h2>
          <label>
            Title
            <input value={title} required onChange={(event) => setTitle(event.target.value)} />
          </label>
          <label>
            Category
            <select
              value={nextCategory}
              onChange={(event) => setNextCategory(event.target.value as DocumentCategory)}
            >
              {documentCategories.map((item) => (
                <option key={item.id} value={item.id}>
                  {item.label}
                </option>
              ))}
            </select>
          </label>
          <label>
            Document date
            <input
              type="date"
              value={documentDate}
              required
              onChange={(event) => setDocumentDate(event.target.value)}
            />
          </label>
          <label>
            File
            <input
              type="file"
              required
              accept=".pdf,.doc,.docx,.ppt,.pptx,.xls,.xlsx,.jpg,.jpeg,.png,.gif,.webp,.txt"
              onChange={(event) => setFile(event.target.files?.[0] ?? null)}
            />
          </label>
          {error ? (
            <p className="error" role="alert">
              {error}
            </p>
          ) : null}
          <div className="dialog-buttons">
            <button type="button" className="secondary" onClick={onClose} disabled={pending}>
              Cancel
            </button>
            <button type="submit" disabled={pending}>
              {pending ? 'Saving…' : 'Add'}
            </button>
          </div>
        </form>
      </div>
    </div>
  )
}

function RemoveDocumentDialog({
  token,
  document,
  onClose,
  onSaved,
}: {
  token: string
  document: SiteDocument
  onClose: () => void
  onSaved: () => void
}) {
  const [error, setError] = useState<string | null>(null)
  const [pending, setPending] = useState(false)

  async function confirm() {
    setPending(true)
    setError(null)
    try {
      await deleteDocument(token, document.id)
      onSaved()
    } catch (caught) {
      setError(documentErrorMessage(caught))
    } finally {
      setPending(false)
    }
  }

  return (
    <div className="dialog-backdrop" role="presentation">
      <div className="dialog" role="dialog" aria-modal="true" aria-labelledby="remove-document-title">
        <h2 id="remove-document-title">Remove document</h2>
        <p>Remove {document.title} from the website?</p>
        {error ? (
          <p className="error" role="alert">
            {error}
          </p>
        ) : null}
        <div className="dialog-buttons">
          <button type="button" className="secondary" onClick={onClose} disabled={pending}>
            Cancel
          </button>
          <button type="button" className="danger" onClick={() => void confirm()} disabled={pending}>
            {pending ? 'Removing…' : 'Remove'}
          </button>
        </div>
      </div>
    </div>
  )
}

function groupByYear(documents: SiteDocument[]) {
  const groups: { year: string; documents: SiteDocument[] }[] = []
  for (const document of documents) {
    const year = document.documentDate.slice(0, 4)
    const current = groups[groups.length - 1]
    if (!current || current.year !== year) {
      groups.push({ year, documents: [document] })
    } else {
      current.documents.push(document)
    }
  }
  return groups
}

function formatDate(value: string) {
  return value.slice(0, 10)
}
