import { useState, type FormEvent } from 'react'
import {
  categoryLabel,
  deleteDocument,
  documentCategories,
  documentErrorMessage,
  fileKind,
  uploadDocument,
  type DocumentCategory,
  type SiteDocument,
} from '../api/documents.ts'
import { useAuth } from '../auth/auth-context.ts'
import { canManageDocuments, isViewOnly, roleLabel } from '../auth/roles.ts'
import { OpsSectionHeader } from './OpsSectionHeader.tsx'
import { useDocuments } from './useDocuments.ts'

export function OpsDocumentsPage() {
  const { session, profile } = useAuth()
  const canManage = canManageDocuments(profile?.role)
  const { documents, loading, error, reload } = useDocuments()
  const [showUpload, setShowUpload] = useState(false)
  const [removing, setRemoving] = useState<SiteDocument | null>(null)

  return (
    <section className="page">
      <OpsSectionHeader
        title="Documents"
        subtitle="Upload and remove the files shown on the public Documents page."
        viewOnly={isViewOnly(profile?.role, 'documents')}
        roleLabel={roleLabel(profile?.role)}
        actions={
          canManage ? (
            <button type="button" onClick={() => setShowUpload((current) => !current)}>
              {showUpload ? 'Close upload' : 'Upload document'}
            </button>
          ) : null
        }
      />
      {error ? (
        <p className="error" role="alert">
          {error}
        </p>
      ) : null}
      {showUpload && canManage && session?.token ? (
        <UploadPanel
          token={session.token}
          onCancel={() => setShowUpload(false)}
          onSaved={() => {
            setShowUpload(false)
            reload()
          }}
        />
      ) : null}
      {removing && session?.token ? (
        <div className="confirm stub-panel">
          <strong>Remove this document?</strong>
          <p className="hint">
            {removing.title} · {categoryLabel(removing.category)} · {removing.documentDate.slice(0, 10)}
          </p>
          <p className="hint">It disappears from the public site immediately.</p>
          <div className="hero-actions">
            <button
              type="button"
              className="danger"
              onClick={() => {
                void deleteDocument(session.token, removing.id).then(() => {
                  setRemoving(null)
                  reload()
                })
              }}
            >
              Remove
            </button>
            <button type="button" className="secondary" onClick={() => setRemoving(null)}>
              Cancel
            </button>
          </div>
        </div>
      ) : null}
      {loading ? <p className="hint">Loading…</p> : null}
      {!loading ? (
        <div className="table-wrap">
          <table>
            <thead>
              <tr>
                <th>Title</th>
                <th>Category</th>
                <th>Date</th>
                <th>Type</th>
                {canManage ? <th>Actions</th> : null}
              </tr>
            </thead>
            <tbody>
              {documents.map((document) => (
                <tr key={document.id}>
                  <td>{document.title}</td>
                  <td>{categoryLabel(document.category)}</td>
                  <td>{document.documentDate.slice(0, 10)}</td>
                  <td>{fileKind(document)}</td>
                  {canManage ? (
                    <td>
                      <button type="button" className="danger" onClick={() => setRemoving(document)}>
                        Remove
                      </button>
                    </td>
                  ) : null}
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      ) : null}
    </section>
  )
}

function UploadPanel({
  token,
  onCancel,
  onSaved,
}: {
  token: string
  onCancel: () => void
  onSaved: () => void
}) {
  const [title, setTitle] = useState('')
  const [category, setCategory] = useState<DocumentCategory>('BoardMeetingMinutes')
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
      await uploadDocument(token, { title: title.trim(), category, documentDate, file })
      onSaved()
    } catch (caught) {
      setError(documentErrorMessage(caught))
    } finally {
      setPending(false)
    }
  }

  return (
    <form className="record" onSubmit={onSubmit}>
      <label>
        Title
        <input value={title} required onChange={(event) => setTitle(event.target.value)} />
      </label>
      <label>
        Category
        <select value={category} onChange={(event) => setCategory(event.target.value as DocumentCategory)}>
          {documentCategories.map((item) => (
            <option key={item.id} value={item.id}>
              {item.label}
            </option>
          ))}
        </select>
      </label>
      <label>
        Document date
        <input type="date" value={documentDate} required onChange={(event) => setDocumentDate(event.target.value)} />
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
        <p className="error wide" role="alert">
          {error}
        </p>
      ) : null}
      <div className="form-actions">
        <button type="submit" disabled={pending}>
          {pending ? 'Saving…' : 'Upload'}
        </button>
        <button type="button" className="secondary" onClick={onCancel} disabled={pending}>
          Cancel
        </button>
      </div>
    </form>
  )
}
