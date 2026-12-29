import { Link } from 'react-router'
import { readHost } from '../host.ts'
import { isNewAve, newAveHome } from './public-content.ts'
import { useTenant } from './useTenant.ts'

export function HomePage() {
  const host = readHost()
  const tenant = useTenant()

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

  return (
    <section className="page public-page">
      <h1>{newAve ? newAveHome.heading : `Welcome to ${name}`}</h1>
      <p className="lede">
        {newAve ? newAveHome.lede : `${name} uses this site for company information, services, and public documents.`}
      </p>
      {newAve
        ? newAveHome.paragraphs.map((paragraph) => <p key={paragraph}>{paragraph}</p>)
        : (
          <p>
            Board minutes, water-quality reports, bylaws, and notices are in Documents. Billing and service details are
            on Services. Emergency and board contacts are on Contact Us.
          </p>
        )}
      <p>
        <Link className="button" to="/documents">
          View documents
        </Link>
      </p>
    </section>
  )
}
