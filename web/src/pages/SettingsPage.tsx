import { useState, type FormEvent } from 'react'
import { ApiError, apiFetch, readErrorCode } from '../api/client.ts'
import { createTenantUser } from '../api/users.ts'
import { useAuth } from '../auth/auth-context.ts'
import { OpsSectionHeader } from './OpsSectionHeader.tsx'

export function SettingsPage() {
  const { session, profile } = useAuth()
  const tenantConsole = Boolean(profile?.tenantId)
  const [currentPassword, setCurrentPassword] = useState('')
  const [newPassword, setNewPassword] = useState('')
  const [error, setError] = useState<string | null>(null)
  const [saved, setSaved] = useState(false)
  const [pending, setPending] = useState(false)
  const [inviteEmail, setInviteEmail] = useState('')
  const [invitePassword, setInvitePassword] = useState('')
  const [inviteRole, setInviteRole] = useState('Board')
  const [inviteError, setInviteError] = useState<string | null>(null)
  const [inviteSaved, setInviteSaved] = useState(false)
  const [invitePending, setInvitePending] = useState(false)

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

  async function onInvite(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!session?.token) {
      return
    }
    setInvitePending(true)
    setInviteError(null)
    setInviteSaved(false)
    try {
      await createTenantUser(session.token, inviteEmail.trim(), invitePassword, inviteRole)
      setInviteEmail('')
      setInvitePassword('')
      setInviteSaved(true)
    } catch (caught) {
      if (caught instanceof ApiError) {
        setInviteError(caught.code)
      } else {
        setInviteError('The API did not respond.')
      }
    } finally {
      setInvitePending(false)
    }
  }

  return (
    <section className={tenantConsole ? 'page' : 'panel'}>
      {tenantConsole ? (
        <OpsSectionHeader title="Settings & Users" subtitle="Staff accounts and the password for this sign-in." />
      ) : (
        <>
          <h1>Settings</h1>
          <p className="lede">Change the password for this sign-in.</p>
        </>
      )}
      <form className={tenantConsole ? 'record stack' : undefined} onSubmit={onSubmit}>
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
          <p className="error" role="alert">
            {error}
          </p>
        ) : null}
        {saved ? <p className="hint">Password changed.</p> : null}
        <button type="submit" disabled={pending}>
          {pending ? 'Saving…' : 'Change password'}
        </button>
      </form>
      {tenantConsole && profile?.role === 'Operator' ? (
        <form className="record stack" onSubmit={onInvite}>
          <h2 className="wide">Invite user</h2>
          <label>
            Email
            <input
              type="email"
              value={inviteEmail}
              required
              onChange={(event) => setInviteEmail(event.target.value)}
            />
          </label>
          <label>
            Temporary password
            <input
              type="password"
              value={invitePassword}
              required
              onChange={(event) => setInvitePassword(event.target.value)}
            />
          </label>
          <label>
            Role
            <select value={inviteRole} onChange={(event) => setInviteRole(event.target.value)}>
              <option value="Operator">Operator</option>
              <option value="BillingClerk">Billing clerk</option>
              <option value="Board">Board</option>
              <option value="Homeowner">Homeowner</option>
            </select>
          </label>
          {inviteError ? (
            <p className="error wide" role="alert">
              {inviteError}
            </p>
          ) : null}
          {inviteSaved ? <p className="hint wide">User created.</p> : null}
          <button type="submit" disabled={invitePending}>
            {invitePending ? 'Saving…' : 'Invite user'}
          </button>
        </form>
      ) : null}
    </section>
  )
}
