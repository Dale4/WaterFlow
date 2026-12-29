import { useEffect, useRef, useState } from 'react'
import { NavLink, useNavigate } from 'react-router'
import { useAuth } from '../auth/auth-context.ts'
import { canWrite } from '../auth/roles.ts'
import { readHost } from '../host.ts'
import { useTenant } from '../pages/useTenant.ts'

export function TopBar() {
  const { status, session, profile, logout } = useAuth()
  const navigate = useNavigate()
  const [open, setOpen] = useState(false)
  const menuRef = useRef<HTMLDivElement>(null)
  const host = readHost()
  const tenant = useTenant()
  const isAdmin = host.kind === 'platform' && profile?.platformRole === 'PlatformAdmin'
  const onTenant = host.kind === 'tenant'
  const canImport = onTenant && canWrite(profile?.role)

  useEffect(() => {
    if (!open) {
      return
    }

    function onPointerDown(event: PointerEvent) {
      if (!menuRef.current?.contains(event.target as Node)) {
        setOpen(false)
      }
    }

    document.addEventListener('pointerdown', onPointerDown)
    return () => document.removeEventListener('pointerdown', onPointerDown)
  }, [open])

  function signOut() {
    setOpen(false)
    logout()
    navigate('/')
  }

  return (
    <header className="topbar">
      <NavLink to="/" className="brand" end>
        {onTenant ? tenant?.name || 'WaterFlow' : 'WaterFlow'}
      </NavLink>
      <nav className="topnav" aria-label="Primary">
        <NavLink to="/" end>
          Home
        </NavLink>
        {onTenant ? <NavLink to="/about">About Us</NavLink> : null}
        {onTenant ? <NavLink to="/services">Services</NavLink> : null}
        {onTenant ? <NavLink to="/documents">Documents</NavLink> : null}
        {onTenant ? <NavLink to="/contact">Contact Us</NavLink> : null}
        {onTenant && profile?.tenantId ? <NavLink to="/accounts">Accounts</NavLink> : null}
        {onTenant && profile?.tenantId ? <NavLink to="/locations">Locations</NavLink> : null}
        {onTenant && profile?.tenantId ? <NavLink to="/meters">Meters</NavLink> : null}
        {onTenant && profile?.tenantId ? <NavLink to="/readings">Readings</NavLink> : null}
        {onTenant && (status === 'anonymous' || ((profile?.tenantId || session?.tenantId) && canWrite(profile?.role ?? session?.role))) ? (
          <NavLink to="/route">Route</NavLink>
        ) : null}
        {onTenant && profile?.tenantId && canImport ? <NavLink to="/transfer">Transfer</NavLink> : null}
        {canImport ? <NavLink to="/import">Import</NavLink> : null}
        {isAdmin ? <NavLink to="/admin">Administration</NavLink> : null}
      </nav>
      <div className="topbar-end">
        {status === 'signed-in' && profile?.tenantName ? (
          <span className="tenant-name">{profile.tenantName}</span>
        ) : null}
        {status === 'restoring' ? null : status === 'signed-in' ? (
          <div className="user-menu" ref={menuRef}>
            <button
              type="button"
              className="account-button"
              aria-expanded={open}
              aria-haspopup="menu"
              onClick={() => setOpen((current) => !current)}
            >
              {profile?.email || 'Account'}
            </button>
            {open ? (
              <div className="menu" role="menu">
                <NavLink role="menuitem" to="/profile" onClick={() => setOpen(false)}>
                  Profile
                </NavLink>
                <NavLink role="menuitem" to="/settings" onClick={() => setOpen(false)}>
                  Settings
                </NavLink>
                <button type="button" role="menuitem" onClick={signOut}>
                  Sign out
                </button>
              </div>
            ) : null}
          </div>
        ) : (
          <NavLink className="sign-in" to="/login">
            Sign In
          </NavLink>
        )}
      </div>
    </header>
  )
}
