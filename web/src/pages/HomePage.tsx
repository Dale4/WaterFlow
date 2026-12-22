import { readHost } from '../host.ts'

export function HomePage() {
  const host = readHost()
  return (
    <section className="page">
      <h1>Welcome</h1>
      <p className="lede">
        {host.kind === 'platform'
          ? 'WaterFlow is the platform for water systems and the people who run them.'
          : 'WaterFlow is the place to manage this water system.'}
      </p>
    </section>
  )
}
