import { Link } from 'react-router'
import { useAuth } from '../auth/auth-context.ts'
import { roleLabel } from '../auth/roles.ts'
import { opsPaths } from '../ops/paths.ts'
import { useTenant } from '../pages/useTenant.ts'

export function OpsHeader({ onMenu }: { onMenu: () => void }) {
  const { profile, logout } = useAuth()
  const tenant = useTenant()
  const company = profile?.tenantName || tenant?.name || 'Water company'

  function signOut() {
    logout()
    window.location.assign('/')
  }

  return (
    <header className="ops-header">
      <div className="ops-header-start">
        <button type="button" className="ops-menu-button" onClick={onMenu}>
          Menu
        </button>
        <div>
          <strong>WaterFlow</strong>
          <span>Operations · {company}</span>
        </div>
      </div>
      <div className="ops-header-end">
        <Link to="/" className="ops-public-link">
          Public site
        </Link>
        <Link to={opsPaths.profile} style={{ color: '#fff' }}>
          {profile?.email || roleLabel(profile?.role)}
        </Link>
        <button type="button" className="ops-sign-out" onClick={signOut}>
          Sign out
        </button>
      </div>
    </header>
  )
}
