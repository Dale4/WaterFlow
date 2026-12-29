import { readHost } from '../host.ts'
import { isNewAve, newAveContact } from './public-content.ts'
import { useTenant } from './useTenant.ts'

export function ContactPage() {
  const host = readHost()
  const tenant = useTenant()
  const name = tenant?.name ?? 'this water system'
  const newAve = host.kind === 'tenant' && isNewAve(tenant?.slug ?? host.slug)

  return (
    <section className="page public-page stack">
      <h1>Contact Us</h1>
      <p className="lede">Emergency repairs, board contacts, and how to reach {name}.</p>
      {newAve ? (
        <div className="grid-3">
          <article className="info-panel">
            <h2>Emergency</h2>
            <div className="panel-body">
              <strong>
                {newAveContact.emergencyName} ·{' '}
                <a href={`tel:${newAveContact.emergencyTel}`}>{newAveContact.emergencyPhone}</a>
              </strong>
              <p className="hint">For leaks, breaks, or loss of water.</p>
            </div>
          </article>
          <article className="info-panel">
            <h2>Board of Directors</h2>
            <div className="panel-body">
              <ul className="contact-list">
                {newAveContact.board.map((member) => (
                  <li key={member.email}>
                    <strong>
                      {member.name}, {member.role}
                    </strong>
                    <a href={`mailto:${member.email}`}>{member.email}</a>
                  </li>
                ))}
              </ul>
            </div>
          </article>
          <article className="info-panel">
            <h2>Mailing address</h2>
            <div className="panel-body">
              <p>{newAveContact.mailing}</p>
              <p>
                <a href={`mailto:${newAveContact.generalEmail}`}>{newAveContact.generalEmail}</a>
              </p>
            </div>
          </article>
        </div>
      ) : (
        <p>Use the water system's published emergency number for repairs, and contact the board for company questions.</p>
      )}
    </section>
  )
}
