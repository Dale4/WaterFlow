import { readHost } from '../host.ts'
import { isNewAve, newAveContact } from './public-content.ts'
import { useTenant } from './useTenant.ts'

export function ContactPage() {
  const host = readHost()
  const tenant = useTenant()
  const name = tenant?.name ?? 'this water system'
  const newAve = host.kind === 'tenant' && isNewAve(tenant?.slug ?? host.slug)

  return (
    <section className="page public-page">
      <h1>Contact Us</h1>
      <p className="lede">Emergency repairs, board contacts, and how to reach {name}.</p>
      {newAve ? (
        <>
          <h2>Emergency or repairs</h2>
          <p>
            Call {newAveContact.emergencyName} at{' '}
            <a href={`tel:${newAveContact.emergencyTel}`}>{newAveContact.emergencyPhone}</a>.
          </p>
          <h2>Board of Directors</h2>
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
          <h2>Mail and general email</h2>
          <p>{newAveContact.mailing}</p>
          <p>
            <a href={`mailto:${newAveContact.generalEmail}`}>{newAveContact.generalEmail}</a>
          </p>
        </>
      ) : (
        <p>Use the water system's published emergency number for repairs, and contact the board for company questions.</p>
      )}
    </section>
  )
}
