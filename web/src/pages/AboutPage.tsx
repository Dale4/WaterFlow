import { readHost } from '../host.ts'
import { isNewAve, newAveAbout, waterWiseUrl } from './public-content.ts'
import { useTenant } from './useTenant.ts'

export function AboutPage() {
  const host = readHost()
  const tenant = useTenant()
  const name = tenant?.name ?? 'this water system'
  const newAve = host.kind === 'tenant' && isNewAve(tenant?.slug ?? host.slug)

  return (
    <section className="page public-page">
      <h1>About Us</h1>
      <p className="lede">{name}</p>
      {newAve ? (
        newAveAbout.paragraphs.map((paragraph) => <p key={paragraph}>{paragraph}</p>)
      ) : (
        <p>
          This page describes the water system, how it is organized, and where shareholders can find company records.
        </p>
      )}
      <h2>Resources</h2>
      <p>
        <a href={waterWiseUrl} rel="noreferrer" target="_blank">
          Use water wisely
        </a>
      </p>
    </section>
  )
}
