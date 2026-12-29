import { NavLink, useLocation } from 'react-router'
import { useAuth } from '../auth/auth-context.ts'
import { canOpenSection, isViewOnly, roleLabel, type ConsoleSection } from '../auth/roles.ts'
import { opsPaths } from '../ops/paths.ts'

const groups: { label: string; items: { section: ConsoleSection; to: string; label: string; end?: boolean }[] }[] = [
  { label: 'Overview', items: [{ section: 'dashboard', to: opsPaths.dashboard, label: 'Dashboard', end: true }] },
  {
    label: 'Operations',
    items: [
      { section: 'meters', to: opsPaths.meters, label: 'Meters & Readings' },
      { section: 'customers', to: opsPaths.accounts, label: 'Customers' },
      { section: 'billing', to: opsPaths.billing, label: 'Billing' },
      { section: 'gateways', to: opsPaths.network, label: 'Gateways' },
    ],
  },
  {
    label: 'Administration',
    items: [
      { section: 'documents', to: opsPaths.documents, label: 'Documents' },
      { section: 'audit', to: opsPaths.audit, label: 'Audit Log' },
      { section: 'settings', to: opsPaths.settings, label: 'Settings' },
    ],
  },
]

export function OpsSidebar({ open, onNavigate }: { open: boolean; onNavigate: () => void }) {
  const { profile } = useAuth()
  const location = useLocation()
  const role = profile?.role

  return (
    <aside className={open ? 'ops-sidebar open' : 'ops-sidebar'}>
      {groups.map((group) => {
        const items = group.items.filter((item) => canOpenSection(role, item.section))
        if (items.length === 0) {
          return null
        }
        return (
          <div key={group.label} className="ops-nav-group">
            <p>{group.label}</p>
            {items.map((item) => (
              <NavLink
                key={item.to}
                to={item.to}
                end={item.end}
                className={({ isActive }) =>
                  isActive || sectionActive(item.section, location.pathname) ? 'active' : undefined
                }
                onClick={onNavigate}
              >
                <span>{item.label}</span>
                {isViewOnly(role, item.section) ? <span className="ops-view">view</span> : null}
              </NavLink>
            ))}
          </div>
        )
      })}
      <p className="ops-who">Signed in as {roleLabel(role)}</p>
    </aside>
  )
}

function sectionActive(section: ConsoleSection, path: string) {
  if (section === 'meters') {
    return path.startsWith('/ops/meters')
  }
  if (section === 'customers') {
    return path.startsWith('/ops/accounts') || path.startsWith('/ops/locations') || path.startsWith('/ops/transfer')
  }
  if (section === 'billing') {
    return path.startsWith('/ops/billing')
  }
  return false
}
