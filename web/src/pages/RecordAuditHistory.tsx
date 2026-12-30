import { useEffect, useState } from 'react'
import { formatAuditWhen, getAudit, type AuditEvent, type AuditQuery } from '../api/audit.ts'
import { ResultTable } from './ResultTable.tsx'

export function RecordAuditHistory({
  token,
  query,
  reloadKey,
}: {
  token: string
  query: AuditQuery
  reloadKey: string
}) {
  const [rows, setRows] = useState<AuditEvent[] | null>(null)
  const [error, setError] = useState<string | null>(null)

  useEffect(() => {
    if (!token) {
      return
    }
    let active = true
    void (async () => {
      try {
        const next = await getAudit(token, query)
        if (active) {
          setRows(next.items)
          setError(null)
        }
      } catch {
        if (active) {
          setRows(null)
          setError('Audit history could not be loaded.')
        }
      }
    })()
    return () => {
      active = false
    }
  }, [token, query.accountId, query.serviceLocationId, reloadKey])

  return (
    <section className="record-section">
      <h2>Who changed this</h2>
      <p className="hint">Who changed this record and when. This list is read-only.</p>
      {error ? (
        <p className="error" role="alert">
          {error}
        </p>
      ) : null}
      {rows && rows.length === 0 ? <p className="hint">No audit rows for this record yet.</p> : null}
      {rows && rows.length > 0 ? (
        <ResultTable
          columns={['When', 'User', 'Action', 'Detail']}
          rows={rows.map((row) => ({
            key: String(row.id),
            cells: [formatAuditWhen(row.occurredAt), row.userEmail, row.action, row.detail || '—'],
          }))}
        />
      ) : null}
    </section>
  )
}
