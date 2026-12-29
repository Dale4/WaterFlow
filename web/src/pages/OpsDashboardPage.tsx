import { Link } from 'react-router'
import { useAuth } from '../auth/auth-context.ts'
import { canOpenSection, isViewOnly, roleLabel } from '../auth/roles.ts'
import { opsPaths } from '../ops/paths.ts'
import { OpsSectionHeader } from './OpsSectionHeader.tsx'

export function OpsDashboardPage() {
  const { profile } = useAuth()
  return (
    <section className="page">
      <OpsSectionHeader
        title="Dashboard"
        subtitle="Readings, alerts, and gateway status for this water company."
        viewOnly={isViewOnly(profile?.role, 'dashboard')}
        roleLabel={roleLabel(profile?.role)}
      />
      <div className="stub-panel">
        Dashboard totals are not available yet. Readings received today, meters not reporting, leak alerts, and gateway
        status will appear here when those summaries are connected.
      </div>
      <p>
        <Link to={opsPaths.meters}>Open meters</Link>
        {canOpenSection(profile?.role, 'billing') ? (
          <>
            {' · '}
            <Link to={opsPaths.billing}>Open billing</Link>
          </>
        ) : null}
      </p>
    </section>
  )
}
