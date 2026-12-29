import { Link } from 'react-router'
import { useAuth } from '../auth/auth-context.ts'
import { canAccessConsole } from '../auth/roles.ts'
import { opsHome, staffLoginPath } from '../ops/paths.ts'
import { useTenant } from '../pages/useTenant.ts'

export function PublicFooter() {
  const tenant = useTenant()
  const { status, profile } = useAuth()
  const staffTo = status === 'signed-in' && canAccessConsole(profile?.role) ? opsHome : staffLoginPath
  const name = tenant?.name || 'this water company'

  return (
    <footer className="public-footer">
      <span>
        © {name} · <Link to="/contact">Contact Us</Link>
      </span>
      <Link className="staff-login" to={staffTo}>
        Staff Login
      </Link>
    </footer>
  )
}
