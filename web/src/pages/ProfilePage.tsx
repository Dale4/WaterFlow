import { useState, type FormEvent } from 'react'
import { ApiError, apiFetch, readErrorCode } from '../api/client.ts'
import { useAuth } from '../auth/auth-context.ts'
import { roleLabel } from '../auth/roles.ts'

function display(value: string | null | undefined) {
  return value && value.length > 0 ? value : '—'
}

export function ProfilePage() {
  const { session, profile, restoreError } = useAuth()
  const role = profile?.platformRole ?? profile?.role ?? null
  const [currentPassword, setCurrentPassword] = useState('')
  const [newPassword, setNewPassword] = useState('')
  const [error, setError] = useState<string | null>(null)
  const [saved, setSaved] = useState(false)
  const [pending, setPending] = useState(false)

  async function onSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    setPending(true)
    setError(null)
    setSaved(false)
    try {
      const response = await apiFetch('/auth/change-password', {
        method: 'POST',
        token: session?.token,
        body: { currentPassword, newPassword },
      })
      if (!response.ok) {
        const code = await readErrorCode(response)
        throw new ApiError(response.status, code)
      }
      setCurrentPassword('')
      setNewPassword('')
      setSaved(true)
    } catch (caught) {
      if (caught instanceof ApiError && caught.code === 'password_change_failed') {
        setError('The current password did not match, or the new password is too weak.')
      } else {
        setError('The API did not respond.')
      }
    } finally {
      setPending(false)
    }
  }

  return (
    <main className={profile?.tenantId ? 'page' : 'panel'}>
      <h1>Profile</h1>
      <p className="lede">This is the account for the current sign-in.</p>
      {restoreError ? (
        <p className="error" role="alert">
          {restoreError}
        </p>
      ) : null}
      <dl>
        <div>
          <dt>Email</dt>
          <dd>{display(profile?.email)}</dd>
        </div>
        <div>
          <dt>Role</dt>
          <dd>{display(profile?.platformRole ? role : roleLabel(role))}</dd>
        </div>
        <div>
          <dt>Tenant</dt>
          <dd>{display(profile?.tenantName)}</dd>
        </div>
      </dl>
      <form className={profile?.tenantId ? 'record stack' : undefined} onSubmit={onSubmit}>
        <h2 className={profile?.tenantId ? 'wide' : undefined}>Change password</h2>
        <label>
          Current password
          <input
            type="password"
            name="currentPassword"
            autoComplete="current-password"
            value={currentPassword}
            required
            onChange={(event) => setCurrentPassword(event.target.value)}
          />
        </label>
        <label>
          New password
          <input
            type="password"
            name="newPassword"
            autoComplete="new-password"
            value={newPassword}
            required
            onChange={(event) => setNewPassword(event.target.value)}
          />
        </label>
        {error ? (
          <p className="error wide" role="alert">
            {error}
          </p>
        ) : null}
        {saved ? <p className="hint wide">Password changed.</p> : null}
        <button type="submit" disabled={pending}>
          {pending ? 'Saving…' : 'Change password'}
        </button>
      </form>
    </main>
  )
}
