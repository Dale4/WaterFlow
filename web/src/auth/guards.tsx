import type { ReactNode } from 'react'
import { Navigate, useLocation } from 'react-router'
import { readHost } from '../host.ts'
import { opsHome, staffLoginPath } from '../ops/paths.ts'
import { RoleBlockedPage } from '../pages/RoleBlockedPage.tsx'
import { useAuth } from './auth-context.ts'
import {
  canAccessConsole,
  canOpenSection,
  canWriteCustomers,
  canWriteMeters,
  type ConsoleSection,
} from './roles.ts'

export function RequirePlatformHost({ children }: { children: ReactNode }) {
  if (readHost().kind !== 'platform') {
    return <Navigate to="/" replace />
  }
  return children
}

export function RequireTenantHost({ children }: { children: ReactNode }) {
  if (readHost().kind !== 'tenant') {
    return <Navigate to="/" replace />
  }
  return children
}

export function RequireAuth({ children }: { children: ReactNode }) {
  const { status } = useAuth()
  const location = useLocation()
  if (status === 'restoring') {
    return <p className="lede">Checking session…</p>
  }
  if (status !== 'signed-in') {
    const login = readHost().kind === 'tenant' ? staffLoginPath : '/login'
    return <Navigate to={login} replace state={{ from: location.pathname + location.search }} />
  }
  return children
}

export function RequireConsole({ children }: { children: ReactNode }) {
  const { status, profile } = useAuth()
  const location = useLocation()
  if (status === 'restoring') {
    return <p className="lede">Checking session…</p>
  }
  if (status !== 'signed-in') {
    return <Navigate to={staffLoginPath} replace state={{ from: location.pathname + location.search }} />
  }
  if (!canAccessConsole(profile?.role)) {
    return <RoleBlockedPage />
  }
  return children
}

export function RequireSection({ section, children }: { section: ConsoleSection; children: ReactNode }) {
  const { status, profile } = useAuth()
  if (status === 'restoring') {
    return <p className="lede">Checking session…</p>
  }
  if (!canOpenSection(profile?.role, section)) {
    return <RoleBlockedPage />
  }
  return children
}

export function RequireWriter({ children }: { children: ReactNode }) {
  const { status, profile } = useAuth()
  if (status === 'restoring') {
    return <p className="lede">Checking session…</p>
  }
  if (status !== 'signed-in' || !canWriteCustomers(profile?.role)) {
    return <Navigate to={opsHome} replace />
  }
  return children
}

export function RequireMeterWriter({ children }: { children: ReactNode }) {
  const { status, profile } = useAuth()
  if (status === 'restoring') {
    return <p className="lede">Checking session…</p>
  }
  if (status !== 'signed-in' || !canWriteMeters(profile?.role)) {
    return <RoleBlockedPage />
  }
  return children
}

export function RequirePlatformAdmin({ children }: { children: ReactNode }) {
  const { status, profile } = useAuth()
  const location = useLocation()
  if (status === 'restoring') {
    return <p className="lede">Checking session…</p>
  }
  if (status !== 'signed-in') {
    return <Navigate to="/login" replace state={{ from: location.pathname + location.search }} />
  }
  if (profile?.platformRole !== 'PlatformAdmin') {
    return <Navigate to="/" replace />
  }
  return children
}
