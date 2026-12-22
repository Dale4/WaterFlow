import type { ReactNode } from 'react'
import { Navigate } from 'react-router'
import { readHost } from '../host.ts'
import { useAuth } from './auth-context.ts'
import { canWrite } from './roles.ts'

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
  if (status === 'restoring') {
    return <p className="lede">Checking session…</p>
  }
  if (status !== 'signed-in') {
    return <Navigate to="/login" replace />
  }
  return children
}

export function RequireWriter({ children }: { children: ReactNode }) {
  const { status, profile } = useAuth()
  if (status === 'restoring') {
    return <p className="lede">Checking session…</p>
  }
  if (status !== 'signed-in' || !canWrite(profile?.role)) {
    return <Navigate to="/" replace />
  }
  return children
}

export function RequireRoute({ children }: { children: ReactNode }) {
  const { status, session, profile } = useAuth()
  if (status === 'restoring') {
    return <p className="lede">Checking session…</p>
  }
  if (status === 'signed-in' && !canWrite(profile?.role ?? session?.role)) {
    return <Navigate to="/" replace />
  }
  return children
}

export function RequirePlatformAdmin({ children }: { children: ReactNode }) {
  const { status, profile } = useAuth()
  if (status === 'restoring') {
    return <p className="lede">Checking session…</p>
  }
  if (status !== 'signed-in' || profile?.platformRole !== 'PlatformAdmin') {
    return <Navigate to="/" replace />
  }
  return children
}
