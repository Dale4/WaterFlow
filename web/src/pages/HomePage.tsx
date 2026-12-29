import { Link } from 'react-router'
import { documentCategories } from '../api/documents.ts'
import { readHost } from '../host.ts'
import { isNewAve, newAveHome } from './public-content.ts'
import { useDocuments } from './useDocuments.ts'
import { useTenant } from './useTenant.ts'

export function HomePage() {
  const host = readHost()
  const tenant = useTenant()
  const { documents } = useDocuments(host.kind === 'tenant')

  if (host.kind !== 'tenant') {
    return (
      <section className="page">
        <h1>Welcome</h1>
        <p className="lede">WaterFlow is the platform for water systems and the people who run them.</p>
      </section>
    )
  }

  const name = tenant?.name ?? 'this water system'
  const newAve = isNewAve(tenant?.slug ?? host.slug)
  const notice = documents.find((document) => document.category === 'Notices')
  const minutes = documents.find((document) => document.category === 'BoardMeetingMinutes')
  const quality = documents.find((document) => document.category === 'WaterQuality')
  const counts = Object.fromEntries(
    documentCategories.map((category) => [
      category.id,
      documents.filter((document) => document.category === category.id).length,
    ]),
  )

  return (
    <section className="page public-page stack">
      <div className="hero">
        <p className="eyebrow">{name}</p>
        <h1>{newAve ? newAveHome.heading : `Welcome to ${name}`}</h1>
        <p className="lede">
          {newAve
            ? newAveHome.lede
            : `${name} uses this site for company information, services, and public documents.`}
        </p>
        {newAve
          ? newAveHome.paragraphs.map((paragraph) => (
              <p key={paragraph} className="hint">
                {paragraph}
              </p>
            ))
          : null}
        <div className="hero-actions">
          <Link className="button" to="/documents">
            Browse documents
          </Link>
          <Link className="button secondary-link" to="/contact">
            Contact the board
          </Link>
        </div>
      </div>
      <div className="grid-3">
        <article className="info-panel">
          <h2>Latest notice</h2>
          <div className="panel-body">
            {notice ? (
              <>
                <strong>{notice.title}</strong>
                <p className="hint">{notice.documentDate.slice(0, 10)}</p>
                <Link to={`/documents/notices?preview=${notice.id}`}>Read the notice</Link>
              </>
            ) : (
              <p className="hint">No notice is posted yet.</p>
            )}
          </div>
        </article>
        <article className="info-panel">
          <h2>Latest board minutes</h2>
          <div className="panel-body">
            {minutes ? (
              <>
                <strong>{minutes.title}</strong>
                <p className="hint">{minutes.documentDate.slice(0, 10)}</p>
                <div className="panel-links">
                  <Link to={`/documents/minutes?preview=${minutes.id}`}>View</Link>
                  <Link to="/documents/minutes">All minutes</Link>
                </div>
              </>
            ) : (
              <p className="hint">No minutes are posted yet.</p>
            )}
          </div>
        </article>
        <article className="info-panel">
          <h2>Water quality</h2>
          <div className="panel-body">
            {quality ? (
              <>
                <strong>{quality.title}</strong>
                <p className="hint">{quality.documentDate.slice(0, 10)}</p>
                <div className="panel-links">
                  <Link to={`/documents/quality?preview=${quality.id}`}>View report</Link>
                  <Link to="/documents/quality">All reports</Link>
                </div>
              </>
            ) : (
              <p className="hint">No water-quality report is posted yet.</p>
            )}
          </div>
        </article>
      </div>
      <div>
        <h2>Find a document</h2>
        <div className="pill-row">
          {documentCategories.map((category) => (
            <Link key={category.id} className="pill" to={`/documents/${category.slug}`}>
              {category.label} ({counts[category.id] ?? 0})
            </Link>
          ))}
        </div>
      </div>
    </section>
  )
}
