import { useEffect, useState } from 'react'
import { formatAuditWhen, getAudit, type AuditList } from '../api/audit.ts'
import { useAuth } from '../auth/auth-context.ts'
import { isViewOnly, roleLabel } from '../auth/roles.ts'
import { OpsSectionHeader } from './OpsSectionHeader.tsx'
import { ResultTable } from './ResultTable.tsx'

export function OpsAuditPage() {
  const { session, profile } = useAuth()
  const token = session?.token ?? ''
  const [user, setUser] = useState('')
  const [action, setAction] = useState('')
  const [from, setFrom] = useState('')
  const [to, setTo] = useState('')
  const [list, setList] = useState<AuditList | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [loading, setLoading] = useState(true)

  useEffect(() => {
    if (!token) {
      return
    }
    let active = true
    setLoading(true)
    void (async () => {
      try {
        const next = await getAudit(token, { user, action, from, to })
        if (active) {
          setList(next)
          setError(null)
        }
      } catch {
        if (active) {
          setList(null)
          setError('The audit log could not be loaded.')
        }
      } finally {
        if (active) {
          setLoading(false)
        }
      }
    })()
    return () => {
      active = false
    }
  }, [token, user, action, from, to])

  return (
    <section className="page">
      <OpsSectionHeader
        title="Audit Log"
        subtitle="Who did what and when. Read only for everyone; rows cannot be edited or deleted."
        viewOnly={isViewOnly(profile?.role, 'audit')}
        roleLabel={roleLabel(profile?.role)}
      />
      <div className="audit-filters">
        <label>
          User
          <select value={user} onChange={(event) => setUser(event.target.value)} aria-label="User">
            <option value="">All users</option>
            {(list?.users ?? []).map((email) => (
              <option key={email} value={email}>
                {email}
              </option>
            ))}
          </select>
        </label>
        <label>
          Action
          <select value={action} onChange={(event) => setAction(event.target.value)} aria-label="Action">
            <option value="">All actions</option>
            {(list?.actions ?? []).map((name) => (
              <option key={name} value={name}>
                {name}
              </option>
            ))}
          </select>
        </label>
        <label>
          From
          <input type="date" value={from} onChange={(event) => setFrom(event.target.value)} aria-label="From date" />
        </label>
        <label>
          To
          <input type="date" value={to} onChange={(event) => setTo(event.target.value)} aria-label="To date" />
        </label>
      </div>
      {error ? (
        <p className="error" role="alert">
          {error}
        </p>
      ) : null}
      {loading ? <p className="hint">Loading…</p> : null}
      {list ? (
        list.items.length === 0 ? (
          <p className="hint">No audit rows match these filters.</p>
        ) : (
          <ResultTable
            columns={['When', 'User', 'Action', 'Record type', 'Record', 'Correlation id']}
            rows={list.items.map((row) => ({
              key: String(row.id),
              cells: [
                formatAuditWhen(row.occurredAt),
                row.userEmail,
                row.action,
                row.recordType,
                row.recordLabel || '—',
                <span key={row.id} className="mono">
                  {row.correlationId}
                </span>,
              ],
            }))}
          />
        )
      ) : null}
      <p className="hint">The correlation id links an audit row to the debug logs for the same request.</p>
    </section>
  )
}
