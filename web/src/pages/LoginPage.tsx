import { useEffect, useState, type FormEvent } from 'react'
import { Navigate, useNavigate } from 'react-router'
import { ApiError, apiFetch } from '../api/client.ts'
import { useAuth } from '../auth/auth-context.ts'
import { readHost } from '../host.ts'

const errorText: Record<string, string> = {
  invalid_credentials: 'invalid_credentials. The email or password did not match.',
  locked_out: 'locked_out. This account is locked. Try again later.',
}

export function LoginPage() {
  const { status, login } = useAuth()
  const navigate = useNavigate()
  const host = readHost()
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const [tenantName, setTenantName] = useState<string | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [pending, setPending] = useState(false)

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
    try {
      await login(email.trim(), password)
      navigate('/')
    } catch (caught) {
      if (caught instanceof ApiError) {
        setError(errorText[caught.code] ?? caught.code)
      } else {
        setError('The API did not respond.')
      }
    } finally {
      setPending(false)
    }
  }

  if (status === 'signed-in') {
    return <Navigate to="/" replace />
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
      <form onSubmit={onSubmit}>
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
        <label>
          Password
          <input
            type="password"
            name="password"
            autoComplete="current-password"
            value={password}
            required
            onChange={(event) => setPassword(event.target.value)}
          />
        </label>
        {error ? (
          <p className="error" role="alert">
            {error}
          </p>
        ) : null}
        <button type="submit" disabled={pending}>
          {pending ? 'Signing in…' : 'Sign in'}
        </button>
      </form>
    </main>
  )
}
