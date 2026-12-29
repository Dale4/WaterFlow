import { Link } from 'react-router'
import { readHost } from '../host.ts'
import { isNewAve, newAveAbout, waterWiseUrl } from './public-content.ts'
import { useDocuments } from './useDocuments.ts'
import { useTenant } from './useTenant.ts'

export function AboutPage() {
  const host = readHost()
  const tenant = useTenant()
  const { documents } = useDocuments()
  const name = tenant?.name ?? 'this water system'
  const newAve = host.kind === 'tenant' && isNewAve(tenant?.slug ?? host.slug)
  const bylaws = documents.find(
    (document) => document.category === 'BylawsAndCompanyInfo' && /bylaw/i.test(document.title),
  )
  const map = documents.find(
    (document) => document.category === 'BylawsAndCompanyInfo' && /map/i.test(document.title),
  )

  return (
    <section className="page public-page stack">
      <h1>About Us</h1>
      <p className="lede">{name}</p>
      {newAve ? (
        newAveAbout.paragraphs.map((paragraph) => <p key={paragraph}>{paragraph}</p>)
      ) : (
        <p>This page describes the water system, how it is organized, and where shareholders can find company records.</p>
      )}
      <div className="grid-3">
        <article className="info-panel">
          <h2>The water system</h2>
          <div className="panel-body">
            <p className="hint">
              {newAve
                ? 'Wells, storage tanks, and distribution lines are described in the company records.'
                : 'Company maps and system notes are kept with the governing documents.'}
            </p>
            {map ? <Link to={`/documents/bylaws?preview=${map.id}`}>View company map</Link> : <Link to="/documents/bylaws">Company info</Link>}
          </div>
        </article>
        <article className="info-panel">
          <h2>Governing documents</h2>
          <div className="panel-body">
            <p className="hint">The ByLaws set out how the company is run and how shareholders vote.</p>
            {bylaws ? (
              <Link to={`/documents/bylaws?preview=${bylaws.id}`}>View ByLaws</Link>
            ) : (
              <Link to="/documents/bylaws">Bylaws & Company Info</Link>
            )}
          </div>
        </article>
        <article className="info-panel">
          <h2>Resources</h2>
          <div className="panel-body">
            <p className="hint">The site’s one outside link lives here instead of in the main menu.</p>
            <a href={waterWiseUrl} rel="noreferrer" target="_blank">
              Use water wisely
            </a>
          </div>
        </article>
      </div>
    </section>
  )
}
