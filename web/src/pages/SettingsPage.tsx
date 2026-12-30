import { useEffect, useState, type FormEvent } from 'react'
import { ApiError, apiFetch, readErrorCode } from '../api/client.ts'
import { documentCategories } from '../api/documents.ts'
import {
  createTenantUser,
  formatSignIn,
  listTenantUsers,
  setTenantUserPassword,
  type TenantUser,
} from '../api/users.ts'
import { useAuth } from '../auth/auth-context.ts'
import { roleLabel } from '../auth/roles.ts'
import { useTenant } from './useTenant.ts'
import { OpsSectionHeader } from './OpsSectionHeader.tsx'
import { ResultTable } from './ResultTable.tsx'

const inviteErrors: Record<string, string> = {
  invalid_user: 'Enter an email and a temporary password.',
  invalid_role: 'Choose a staff role.',
  email_in_use: 'That email is already in use.',
  invalid_password: 'The temporary password is too weak.',
}

export function SettingsPage() {
  const { session, profile } = useAuth()
  const tenantConsole = Boolean(profile?.tenantId)
  const token = session?.token ?? ''
  const tenant = useTenant()
  const [users, setUsers] = useState<TenantUser[] | null>(null)
  const [loadError, setLoadError] = useState<string | null>(null)
  const [showInvite, setShowInvite] = useState(false)
  const [inviteEmail, setInviteEmail] = useState('')
  const [invitePassword, setInvitePassword] = useState('')
  const [inviteRole, setInviteRole] = useState('Board')
  const [inviteError, setInviteError] = useState<string | null>(null)
  const [inviteSaved, setInviteSaved] = useState(false)
  const [invitePending, setInvitePending] = useState(false)
  const [passwordUser, setPasswordUser] = useState<TenantUser | null>(null)
  const [newPassword, setNewPassword] = useState('')
  const [passwordError, setPasswordError] = useState<string | null>(null)
  const [passwordSaved, setPasswordSaved] = useState(false)
  const [passwordPending, setPasswordPending] = useState(false)
  const [currentPassword, setCurrentPassword] = useState('')
  const [platformNewPassword, setPlatformNewPassword] = useState('')
  const [platformError, setPlatformError] = useState<string | null>(null)
  const [platformSaved, setPlatformSaved] = useState(false)
  const [platformPending, setPlatformPending] = useState(false)

  async function reload() {
    if (!token) {
      return
    }
    try {
      setUsers(await listTenantUsers(token))
      setLoadError(null)
    } catch {
      setUsers(null)
      setLoadError('Staff accounts could not be loaded.')
    }
  }

  useEffect(() => {
    if (!tenantConsole || !token) {
      return
    }
    void reload()
  }, [tenantConsole, token])

  async function onInvite(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!token) {
      return
    }
    setInvitePending(true)
    setInviteError(null)
    setInviteSaved(false)
    try {
      await createTenantUser(token, inviteEmail.trim(), invitePassword, inviteRole)
      setInviteEmail('')
      setInvitePassword('')
      setInviteSaved(true)
      await reload()
    } catch (caught) {
      if (caught instanceof ApiError) {
        setInviteError(inviteErrors[caught.code] ?? 'The user could not be created.')
      } else {
        setInviteError('The API did not respond.')
      }
    } finally {
      setInvitePending(false)
    }
  }

  async function onSetPassword(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!token || !passwordUser) {
      return
    }
    setPasswordPending(true)
    setPasswordError(null)
    setPasswordSaved(false)
    try {
      await setTenantUserPassword(token, passwordUser.id, newPassword)
      setNewPassword('')
      setPasswordSaved(true)
    } catch (caught) {
      if (caught instanceof ApiError && caught.code === 'invalid_password') {
        setPasswordError('The new password is too weak.')
      } else {
        setPasswordError('The password could not be set.')
      }
    } finally {
      setPasswordPending(false)
    }
  }

  async function onPlatformPassword(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    setPlatformPending(true)
    setPlatformError(null)
    setPlatformSaved(false)
    try {
      const response = await apiFetch('/auth/change-password', {
        method: 'POST',
        token: session?.token,
        body: { currentPassword, newPassword: platformNewPassword },
      })
      if (!response.ok) {
        const code = await readErrorCode(response)
        throw new ApiError(response.status, code)
      }
      setCurrentPassword('')
      setPlatformNewPassword('')
      setPlatformSaved(true)
    } catch (caught) {
      if (caught instanceof ApiError && caught.code === 'password_change_failed') {
        setPlatformError('The current password did not match, or the new password is too weak.')
      } else {
        setPlatformError('The API did not respond.')
      }
    } finally {
      setPlatformPending(false)
    }
  }

  if (!tenantConsole) {
    return (
      <section className="panel">
        <h1>Settings</h1>
        <p className="lede">Change the password for this sign-in.</p>
        <form onSubmit={onPlatformPassword}>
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
              value={platformNewPassword}
              required
              onChange={(event) => setPlatformNewPassword(event.target.value)}
            />
          </label>
          {platformError ? (
            <p className="error" role="alert">
              {platformError}
            </p>
          ) : null}
          {platformSaved ? <p className="hint">Password changed.</p> : null}
          <button type="submit" disabled={platformPending}>
            {platformPending ? 'Saving…' : 'Change password'}
          </button>
        </form>
      </section>
    )
  }

  return (
    <section className="page">
      <OpsSectionHeader
        title="Settings & Users"
        subtitle="Staff accounts, roles, and company settings."
        actions={
          <button type="button" onClick={() => setShowInvite((current) => !current)}>
            {showInvite ? 'Close invite' : 'Invite user'}
          </button>
        }
      />
      {loadError ? (
        <p className="error" role="alert">
          {loadError}
        </p>
      ) : null}
      {showInvite ? (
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
      {users ? (
        users.length === 0 ? (
          <p className="hint">No staff accounts yet.</p>
        ) : (
          <ResultTable
            columns={['User', 'Email', 'Role', 'Last sign-in', 'Status', 'Actions']}
            rows={users.map((user) => ({
              key: user.id,
              cells: [
                user.email,
                user.email,
                roleLabel(user.role),
                formatSignIn(user.lastSignedInAt),
                <span key={`${user.id}-status`} className={user.status === 'Active' ? 'tag good' : 'tag'}>
                  {user.status}
                </span>,
                <button
                  key={`${user.id}-password`}
                  type="button"
                  className="linkish"
                  onClick={() => {
                    setPasswordUser(user)
                    setNewPassword('')
                    setPasswordError(null)
                    setPasswordSaved(false)
                  }}
                >
                  Set password
                </button>,
              ],
            }))}
          />
        )
      ) : loadError ? null : (
        <p className="hint">Loading…</p>
      )}
      {passwordUser ? (
        <form className="record stack" onSubmit={onSetPassword}>
          <h2 className="wide">Set password for {passwordUser.email}</h2>
          <label>
            New password
            <input
              type="password"
              value={newPassword}
              required
              onChange={(event) => setNewPassword(event.target.value)}
            />
          </label>
          {passwordError ? (
            <p className="error wide" role="alert">
              {passwordError}
            </p>
          ) : null}
          {passwordSaved ? <p className="hint wide">Password set.</p> : null}
          <div className="form-actions">
            <button type="submit" disabled={passwordPending}>
              {passwordPending ? 'Saving…' : 'Set password'}
            </button>
            <button type="button" className="linkish" onClick={() => setPasswordUser(null)}>
              Cancel
            </button>
          </div>
        </form>
      ) : null}
      <div className="settings-panels">
        <section className="panel">
          <div className="panel-head">
            <h2>Company</h2>
          </div>
          <p>{tenant?.name ?? '—'}</p>
          <p className="hint">Public site address: {tenant?.slug ?? '—'}</p>
          <p className="hint">Time zone: Pacific</p>
        </section>
        <section className="panel">
          <div className="panel-head">
            <h2>Document categories</h2>
          </div>
          <p>{documentCategories.map((category) => category.label).join(' · ')}</p>
          <p className="hint">Categories are the same for every water company in this release.</p>
        </section>
      </div>
    </section>
  )
}
