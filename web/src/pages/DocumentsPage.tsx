import { useMemo, useState } from 'react'
import { Link, useNavigate, useParams, useSearchParams } from 'react-router'
import {
  canPreview,
  categoryBySlug,
  categoryLabel,
  documentCategories,
  documentFileUrl,
  fileKind,
  formatFileSize,
  type SiteDocument,
} from '../api/documents.ts'
import { useTenant } from './useTenant.ts'
import { useDocuments } from './useDocuments.ts'

export function DocumentsPage() {
  const tenant = useTenant()
  const { categorySlug } = useParams()
  const [params, setParams] = useSearchParams()
  const navigate = useNavigate()
  const { documents, loading, error } = useDocuments()
  const search = params.get('search') ?? ''
  const year = params.get('year') ?? 'all'
  const previewId = Number(params.get('preview') ?? '')
  const selected = categoryBySlug(categorySlug)
  const searching = search.trim().length > 0
  const [openYears, setOpenYears] = useState<Record<string, boolean>>({})
  const preview = documents.find((document) => document.id === previewId) ?? null

  const years = useMemo(() => {
    const values = new Set<string>()
    for (const document of documents) {
      values.add(document.documentDate.slice(0, 4))
    }
    return [...values].sort((a, b) => b.localeCompare(a))
  }, [documents])

  const counts = useMemo(() => {
    const next: Record<string, number> = { all: documents.length }
    for (const category of documentCategories) {
      next[category.id] = documents.filter((document) => document.category === category.id).length
    }
    return next
  }, [documents])

  const matches = useMemo(() => {
    const query = search.trim().toLowerCase()
    return documents.filter((document) => {
      if (!searching && selected && document.category !== selected.id) {
        return false
      }
      if (year !== 'all' && document.documentDate.slice(0, 4) !== year) {
        return false
      }
      if (!searching) {
        return true
      }
      const haystack = `${document.title} ${document.documentDate.slice(0, 4)} ${categoryLabel(document.category)} ${document.fileName}`
      return haystack.toLowerCase().includes(query)
    })
  }, [documents, search, searching, selected, year])

  function setFilter(next: { search?: string; year?: string; preview?: number | null }) {
    const copy = new URLSearchParams(params)
    if (next.search !== undefined) {
      if (next.search) copy.set('search', next.search)
      else copy.delete('search')
    }
    if (next.year !== undefined) {
      if (next.year && next.year !== 'all') copy.set('year', next.year)
      else copy.delete('year')
    }
    if (next.preview !== undefined) {
      if (next.preview) copy.set('preview', String(next.preview))
      else copy.delete('preview')
    }
    setParams(copy)
  }

  function openCategory(slug: string | null) {
    navigate(slug ? `/documents/${slug}` : '/documents')
  }

  return (
    <section className="page public-page stack">
      <div className="docs-toolbar">
        <div>
          <h1>Documents</h1>
          <p className="lede">
            Board records, shareholder meetings, water quality, projects, company information, and notices for{' '}
            {tenant?.name ?? 'this water system'}.
          </p>
        </div>
        <div className="docs-filters">
          <input
            className="search"
            value={search}
            placeholder="Search all documents"
            aria-label="Search documents"
            onChange={(event) => setFilter({ search: event.target.value, preview: null })}
          />
          <select aria-label="Filter by year" value={year} onChange={(event) => setFilter({ year: event.target.value })}>
            <option value="all">All years</option>
            {years.map((value) => (
              <option key={value} value={value}>
                {value}
              </option>
            ))}
          </select>
        </div>
      </div>
      {error ? (
        <p className="error" role="alert">
          {error}
        </p>
      ) : null}
      <div className="docs-layout">
        <label className="docs-cats-select">
          Category
          <select
            value={searching ? 'all' : (selected?.slug ?? 'all')}
            onChange={(event) => openCategory(event.target.value === 'all' ? null : event.target.value)}
          >
            <option value="all">All categories ({counts.all})</option>
            {documentCategories.map((category) => (
              <option key={category.id} value={category.slug}>
                {category.label} ({counts[category.id] ?? 0})
              </option>
            ))}
          </select>
        </label>
        <div className="docs-cats">
          <button type="button" className={!selected && !searching ? 'on' : undefined} onClick={() => openCategory(null)}>
            <span>All categories</span>
            <span>{counts.all}</span>
          </button>
          {documentCategories.map((category) => (
            <button
              key={category.id}
              type="button"
              className={selected?.id === category.id && !searching ? 'on' : undefined}
              onClick={() => openCategory(category.slug)}
            >
              <span>{category.label}</span>
              <span>{counts[category.id] ?? 0}</span>
            </button>
          ))}
        </div>
        <div className="docs-main">
          {preview ? <DocumentPreview document={preview} onClose={() => setFilter({ preview: null })} /> : null}
          <div className="docs-toolbar">
            <h2>{searching ? 'Search results' : selected ? selected.label : 'Choose a category'}</h2>
            {selected && !searching ? (
              <span className="hint">{selected.groupByYear ? 'Grouped by year, newest first' : 'Newest first'}</span>
            ) : null}
          </div>
          {loading ? <p className="hint">Loading…</p> : null}
          {!loading && !searching && !selected ? (
            <div className="cat-grid">
              {documentCategories.map((category) => (
                <Link key={category.id} className="cat-card" to={`/documents/${category.slug}`}>
                  <strong>{category.label}</strong>
                  <p className="hint">{category.blurb}</p>
                  <p>
                    {counts[category.id] ?? 0} {(counts[category.id] ?? 0) === 1 ? 'document' : 'documents'} →
                  </p>
                </Link>
              ))}
            </div>
          ) : null}
          {!loading && (searching || selected) && matches.length === 0 ? (
            <div className="empty-docs">No documents match this search. Try a year, a category name, or a shorter word.</div>
          ) : null}
          {!loading && (searching || (selected && !selected.groupByYear)) && matches.length > 0 ? (
            <div>
              {searching ? (
                <p className="hint">
                  {matches.length} matching {matches.length === 1 ? 'document' : 'documents'} across all categories
                </p>
              ) : null}
              {matches.map((document) => (
                <DocumentRow
                  key={document.id}
                  document={document}
                  showCategory={searching}
                  onView={() => setFilter({ preview: document.id })}
                />
              ))}
            </div>
          ) : null}
          {!loading && selected?.groupByYear && !searching
            ? groupByYear(matches).map((group, index) => {
                const key = `${selected.id}:${group.year}`
                const open = openYears[key] ?? index === 0
                return (
                  <div key={group.year} className="year-block">
                    <button type="button" onClick={() => setOpenYears((current) => ({ ...current, [key]: !open }))}>
                      <span>
                        {open ? '▾' : '▸'} {group.year}
                      </span>
                      <span className="hint">{group.documents.length} shown</span>
                    </button>
                    {open
                      ? group.documents.map((document) => (
                          <DocumentRow
                            key={document.id}
                            document={document}
                            onView={() => setFilter({ preview: document.id })}
                          />
                        ))
                      : null}
                  </div>
                )
              })
            : null}
        </div>
      </div>
    </section>
  )
}

function DocumentRow({
  document,
  showCategory,
  onView,
}: {
  document: SiteDocument
  showCategory?: boolean
  onView: () => void
}) {
  return (
    <div className="doc-row">
      <div className="grow">
        <div>{document.title}</div>
        <div className="hint">
          {document.documentDate.slice(0, 10)}
          {showCategory ? ` · ${categoryLabel(document.category)}` : ''}
        </div>
      </div>
      <span className="file-tag">{fileKind(document)}</span>
      <span className="hint">{formatFileSize(document.sizeBytes)}</span>
      <button type="button" className="secondary" onClick={onView}>
        View
      </button>
      <a href={documentFileUrl(document.id, 'attachment')}>Download</a>
    </div>
  )
}

function DocumentPreview({ document, onClose }: { document: SiteDocument; onClose: () => void }) {
  const inline = documentFileUrl(document.id, 'inline')
  return (
    <div className="doc-preview">
      <div className="docs-toolbar" style={{ padding: '0.7rem 0.9rem' }}>
        <div>
          <strong>{document.title}</strong>
          <div className="hint">
            {categoryLabel(document.category)} · {document.documentDate.slice(0, 10)} · {fileKind(document)} ·{' '}
            {formatFileSize(document.sizeBytes)}
          </div>
        </div>
        <div className="hero-actions">
          <a className="button" href={documentFileUrl(document.id, 'attachment')}>
            Download
          </a>
          <button type="button" className="secondary" onClick={onClose}>
            Close preview
          </button>
        </div>
      </div>
      {canPreview(document) ? (
        fileKind(document) === 'Image' ? (
          <img src={inline} alt={document.title} />
        ) : (
          <iframe title={document.title} src={inline} />
        )
      ) : (
        <div className="panel-body">
          <p>This file type cannot be previewed here.</p>
          <p>
            <a href={inline} target="_blank" rel="noreferrer">
              Open in new tab
            </a>{' '}
            or download the file.
          </p>
        </div>
      )}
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
