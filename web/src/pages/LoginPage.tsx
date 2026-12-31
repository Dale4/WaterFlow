import { useEffect, useState, type FormEvent } from 'react'
import { Link, Navigate, useLocation, useNavigate } from 'react-router'
import { ApiError, apiFetch } from '../api/client.ts'
import { useAuth } from '../auth/auth-context.ts'
import { canAccessConsole } from '../auth/roles.ts'
import { clearSessionNotice, peekSessionNotice } from '../auth/session.ts'
import { readHost } from '../host.ts'
import { opsHome } from '../ops/paths.ts'
import { PasswordInput } from './PasswordInput.tsx'

const errorText: Record<string, string> = {
  invalid_credentials: 'The email or password did not match.',
  locked_out: 'This account is locked. Try again later.',
}

export function LoginPage({ staff = false }: { staff?: boolean }) {
  const { status, profile, login } = useAuth()
  const navigate = useNavigate()
  const location = useLocation()
  const host = readHost()
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const [tenantName, setTenantName] = useState<string | null>(null)
  const [error, setError] = useState<string | null>(() => peekSessionNotice())
  const [pending, setPending] = useState(false)
  const from = (location.state as { from?: string } | null)?.from

  useEffect(() => {
    if (host.kind !== 'tenant') {
      return
    }

    let active = true
    void (async () => {
      try {
        const response = await apiFetch('/tenant')
        if (!response.ok) {
          return
        }
        const body = (await response.json()) as { name?: string }
        if (active && body.name) {
          setTenantName(body.name)
        }
      } catch {
        // The login form still works if the tenant name cannot be loaded.
      }
    })()

    return () => {
      active = false
    }
  }, [host.kind])

  async function onSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    setPending(true)
    setError(null)
    clearSessionNotice()
    try {
      await login(email.trim(), password)
    } catch (caught) {
      if (caught instanceof ApiError) {
        setError(errorText[caught.code] ?? 'The email or password did not match.')
      } else {
        setError('The API did not respond.')
      }
    } finally {
      setPending(false)
    }
  }

  useEffect(() => {
    if (status !== 'signed-in') {
      return
    }
    clearSessionNotice()
    if (host.kind === 'platform') {
      navigate(from && from !== '/login' ? from : '/', { replace: true })
      return
    }
    if (canAccessConsole(profile?.role)) {
      navigate(from && from.startsWith('/ops') ? from : opsHome, { replace: true })
      return
    }
    navigate('/', { replace: true })
  }, [status, profile?.role, host.kind, from, navigate])

  if (status === 'signed-in') {
    return <Navigate to={host.kind === 'tenant' && canAccessConsole(profile?.role) ? opsHome : '/'} replace />
  }

  const form = (
    <form onSubmit={onSubmit}>
      {staff ? <p className="lede">Sign in with your staff account{tenantName ? ` for ${tenantName}` : ''}.</p> : null}
      <label>
        Email
        <input
          type="email"
          name="email"
          autoComplete="username"
          value={email}
          required
          onChange={(event) => setEmail(event.target.value)}
        />
      </label>
      <PasswordInput
        label="Password"
        name="password"
        autoComplete="current-password"
        value={password}
        required
        onChange={setPassword}
      />
      {error ? (
        <p className="error" role="alert">
          {error}
        </p>
      ) : null}
      <button type="submit" disabled={pending}>
        {pending ? 'Signing in…' : 'Sign in'}
      </button>
      {staff ? (
        <Link className="back" to="/">
          ← Back to the public site
        </Link>
      ) : null}
    </form>
  )

  if (staff) {
    return (
      <div className="staff-login-wrap">
        <div className="staff-login-card">
          <div className="login-head">
            <strong>WaterFlow Operations</strong>
            <span>Staff sign-in</span>
          </div>
          {form}
        </div>
      </div>
    )
  }

  return (
    <main className="panel">
      <h1>WaterFlow</h1>
      <p className="lede">
        {host.kind === 'platform'
          ? 'Sign in to the platform.'
          : tenantName
            ? `Sign in to ${tenantName}.`
            : 'Sign in to continue.'}
      </p>
      {form}
    </main>
  )
}
