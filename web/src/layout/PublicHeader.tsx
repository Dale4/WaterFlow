import { useState } from 'react'
import { NavLink } from 'react-router'
import { useTenant } from '../pages/useTenant.ts'

const links = [
  { to: '/', label: 'Home', end: true },
  { to: '/about', label: 'About Us' },
  { to: '/services', label: 'Services' },
  { to: '/documents', label: 'Documents' },
  { to: '/contact', label: 'Contact Us' },
] as const

export function PublicHeader() {
  const tenant = useTenant()
  const [open, setOpen] = useState(false)
  const name = tenant?.name || 'Water company'

  return (
    <header className="public-header">
      <NavLink to="/" className="public-brand" end onClick={() => setOpen(false)}>
        <span className="public-mark" aria-hidden="true" />
        <span>{name}</span>
      </NavLink>
      <button
        type="button"
        className="public-menu-button"
        aria-expanded={open}
        aria-controls="public-nav"
        onClick={() => setOpen((current) => !current)}
      >
        Menu
      </button>
      <nav id="public-nav" className={open ? 'public-nav open' : 'public-nav'} aria-label="Primary">
        {links.map((link) => (
          <NavLink
            key={link.to}
            to={link.to}
            end={'end' in link ? link.end : false}
            onClick={() => setOpen(false)}
          >
            {link.label}
          </NavLink>
        ))}
      </nav>
    </header>
  )
}
