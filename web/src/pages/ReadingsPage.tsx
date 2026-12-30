import { useEffect, useState } from 'react'
import { Link } from 'react-router'
import { formatAddress } from '../api/directory.ts'
import { listCycleReadings, type ReadingCycle, type ReadingCycleRow } from '../api/readings.ts'
import { useAuth } from '../auth/auth-context.ts'
import { opsPaths } from '../ops/paths.ts'
import { ResultTable } from './ResultTable.tsx'
import { formatRegister } from './reading-check.ts'

function monthLabel(value: string) {
  const [year, month] = value.split('-').map(Number)
  if (!year || !month) {
    return value
  }
  return new Date(year, month - 1, 1).toLocaleDateString('en-US', { month: 'short' })
}

function registerText(value: number | null) {
  return value === null ? '—' : formatRegister(value)
}

export function ReadingsPage() {
  const { session, profile } = useAuth()
  const [query, setQuery] = useState('')
  const [source, setSource] = useState('all')
  const [status, setStatus] = useState('all')
  const [cycle, setCycle] = useState<ReadingCycle | null>(null)
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState<string | null>(null)
  const enabled = Boolean(profile?.tenantId && session?.token)

  useEffect(() => {
    if (!enabled || !session?.token) {
      return
    }
    let active = true
    setLoading(true)
    setError(null)
    const handle = window.setTimeout(() => {
      void (async () => {
        try {
          const next = await listCycleReadings(session.token, query, source, status)
          if (active) {
            setCycle(next)
          }
        } catch {
          if (active) {
            setCycle(null)
            setError('These readings could not be loaded.')
          }
        } finally {
          if (active) {
            setLoading(false)
          }
        }
      })()
    }, 200)
    return () => {
      active = false
      window.clearTimeout(handle)
    }
  }, [enabled, session?.token, query, source, status])

  if (!enabled) {
    return (
      <section className="page">
        <h1>Readings</h1>
        <p className="lede">Sign in to a water system to see readings.</p>
      </section>
    )
  }

  const rows = cycle?.rows ?? []
  const prev2 = cycle ? monthLabel(cycle.previous2Month) : 'Prev 2'
  const prev1 = cycle ? monthLabel(cycle.previous1Month) : 'Prev 1'
  const current = cycle ? monthLabel(cycle.cycleMonth) : 'This month'

  return (
    <section className="page">
      <h1>Readings</h1>
      <p className="lede">This cycle, one row per installed meter. Usage is the difference between register values.</p>
      <div className="toolbar">
        <label className="search">
          Search
          <input
            type="search"
            value={query}
            placeholder="Account, address, or serial"
            autoComplete="off"
            onChange={(event) => setQuery(event.target.value)}
          />
        </label>
        <label>
          Source
          <select value={source} onChange={(event) => setSource(event.target.value)}>
            <option value="all">All sources</option>
            <option value="Manual">Manual</option>
            <option value="LoRaWAN">LoRaWAN</option>
            <option value="Import">Import</option>
            <option value="Estimated">Estimated</option>
          </select>
        </label>
        <label>
          Status
          <select value={status} onChange={(event) => setStatus(event.target.value)}>
            <option value="all">All statuses</option>
            <option value="Flagged">Flagged</option>
            <option value="Unread">Unread</option>
            <option value="Read">Read</option>
            <option value="No access">No access</option>
          </select>
        </label>
      </div>
      {error ? (
        <p className="error" role="alert">
          {error}
        </p>
      ) : null}
      {loading ? <p className="hint">Loading…</p> : null}
      {!loading && rows.length === 0 ? <p className="hint">No meters match this search.</p> : null}
      {!loading && rows.length > 0 ? (
        <ResultTable
          columns={[
            'Route',
            'Account',
            'Customer',
            'Address',
            'Serial',
            `${prev2} read`,
            `${prev1} read`,
            `${current} read`,
            `${current} usage`,
            'Source',
            'Status',
          ]}
          rows={rows.map((row: ReadingCycleRow) => ({
            key: String(row.serviceLocationId),
            cells: [
              row.route || '—',
              row.accountNumber ?? '—',
              row.customerName ?? '—',
              <Link key={`${row.serviceLocationId}-location`} to={opsPaths.location(row.serviceLocationId)}>
                {row.locationCode}{' '}
                <span className="muted">{formatAddress(row.streetAddress, row.unit, row.city, row.state, row.zip)}</span>
              </Link>,
              row.serialNo,
              registerText(row.previous2Register),
              registerText(row.previous1Register),
              registerText(row.currentRegister),
              registerText(row.usage),
              row.source ?? '—',
              row.status === 'Flagged' ? <span className="flag">Flagged</span> : row.status,
            ],
          }))}
        />
      ) : null}
    </section>
  )
}
