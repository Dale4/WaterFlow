import { readHost } from '../host.ts'
import { isNewAve, newAveServices } from './public-content.ts'
import { useTenant } from './useTenant.ts'

export function ServicesPage() {
  const host = readHost()
  const tenant = useTenant()
  const name = tenant?.name ?? 'this water system'
  const newAve = host.kind === 'tenant' && isNewAve(tenant?.slug ?? host.slug)

  return (
    <section className="page public-page">
      <h1>Services</h1>
      <p className="lede">Billing, maintenance, and how water service works at {name}.</p>
      {newAve ? (
        <>
          <h2>{newAveServices.billing.name}</h2>
          {newAveServices.billing.lines.map((line) => (
            <p key={line}>{line}</p>
          ))}
          {newAveServices.billing.paragraphs.map((paragraph) => (
            <p key={paragraph}>{paragraph}</p>
          ))}
          <h2>Water bill charges</h2>
          <ul>
            {newAveServices.billing.charges.map((charge) => (
              <li key={charge}>{charge}</li>
            ))}
          </ul>
          <p>{newAveServices.billing.assessment}</p>
          <h2>Maintenance operators</h2>
          <ul>
            {newAveServices.operators.map((operator) => (
              <li key={operator}>{operator}</li>
            ))}
          </ul>
        </>
      ) : (
        <p>Contact the water system for billing questions, meter service, and maintenance.</p>
      )}
    </section>
  )
}
