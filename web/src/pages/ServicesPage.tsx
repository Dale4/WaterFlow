import { Link } from 'react-router'
import { readHost } from '../host.ts'
import { isNewAve, newAveServices } from './public-content.ts'
import { useTenant } from './useTenant.ts'

export function ServicesPage() {
  const host = readHost()
  const tenant = useTenant()
  const name = tenant?.name ?? 'this water system'
  const newAve = host.kind === 'tenant' && isNewAve(tenant?.slug ?? host.slug)

  return (
    <section className="page public-page stack">
      <h1>Services</h1>
      <p className="lede">Billing, maintenance, and how water service works at {name}.</p>
      <div className="grid-3">
        <article className="info-panel">
          <h2>Start or transfer service</h2>
          <div className="panel-body">
            <p className="hint">Contact the board to open, transfer, or close an account when a property changes hands.</p>
            <Link to="/contact">Contact Us</Link>
          </div>
        </article>
        <article className="info-panel">
          <h2>Billing and rates</h2>
          <div className="panel-body">
            {newAve ? (
              <>
                {newAveServices.billing.paragraphs.map((paragraph) => (
                  <p key={paragraph} className="hint">
                    {paragraph}
                  </p>
                ))}
                <ul>
                  {newAveServices.billing.charges.map((charge) => (
                    <li key={charge}>{charge}</li>
                  ))}
                </ul>
                <p className="hint">{newAveServices.billing.assessment}</p>
                <p className="hint">
                  {newAveServices.billing.name}: {newAveServices.billing.lines.join(' · ')}
                </p>
              </>
            ) : (
              <p className="hint">How bills are calculated and when they are due. Rate changes are posted under Notices.</p>
            )}
            <Link to="/documents/notices">See notices</Link>
          </div>
        </article>
        <article className="info-panel">
          <h2>Leaks and outages</h2>
          <div className="panel-body">
            {newAve ? (
              <ul>
                {newAveServices.operators.map((operator) => (
                  <li key={operator}>{operator}</li>
                ))}
              </ul>
            ) : (
              <p className="hint">Report a leak or loss of pressure. The emergency number is on Contact Us.</p>
            )}
            <Link to="/contact">Contact Us</Link>
          </div>
        </article>
      </div>
    </section>
  )
}
