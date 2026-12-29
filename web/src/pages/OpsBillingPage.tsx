import { NavLink, useParams } from 'react-router'
import { useAuth } from '../auth/auth-context.ts'
import { isViewOnly, roleLabel } from '../auth/roles.ts'
import { opsPaths } from '../ops/paths.ts'
import { OpsSectionHeader } from './OpsSectionHeader.tsx'

const tabs = [
  { id: 'cycles', label: 'Billing cycles' },
  { id: 'rates', label: 'Rates' },
  { id: 'invoices', label: 'Invoices' },
  { id: 'payments', label: 'Payments' },
  { id: 'delinquencies', label: 'Delinquencies' },
] as const

export function OpsBillingPage() {
  const { profile } = useAuth()
  const { tab } = useParams()
  const current = tabs.some((item) => item.id === tab) ? tab : 'cycles'
  const label = tabs.find((item) => item.id === current)?.label ?? 'Billing cycles'

  return (
    <section className="page">
      <OpsSectionHeader
        title="Billing"
        subtitle="Cycles, rates, invoices, payments, and delinquencies."
        viewOnly={isViewOnly(profile?.role, 'billing')}
        roleLabel={roleLabel(profile?.role)}
      />
      <div className="ops-tabs">
        {tabs.map((item) => (
          <NavLink key={item.id} to={opsPaths.billingTab(item.id)} className={current === item.id ? 'active' : undefined}>
            {item.label}
          </NavLink>
        ))}
      </div>
      <div className="stub-panel">{label} is not available yet. Billing rules and records will appear here after they are specified.</div>
    </section>
  )
}
