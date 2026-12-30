import { useEffect, useState } from 'react'
import { Link } from 'react-router'
import { getBillingCycles, type BillingCycle } from '../api/billing.ts'
import { formatAddress } from '../api/directory.ts'
import { getDashboard, type DashboardSummary } from '../api/dashboard.ts'
import { useAuth } from '../auth/auth-context.ts'
import { canOpenSection, isViewOnly, roleLabel } from '../auth/roles.ts'
import { opsPaths } from '../ops/paths.ts'
import { OpsSectionHeader } from './OpsSectionHeader.tsx'

function dayLabel(value: string) {
  const [year, month, day] = value.split('-').map(Number)
  if (!year || !month || !day) {
    return value
  }
  return new Date(year, month - 1, day).toLocaleDateString('en-US', { weekday: 'short' })
}

export function OpsDashboardPage() {
  const { session, profile } = useAuth()
  const token = session?.token ?? ''
  const [summary, setSummary] = useState<DashboardSummary | null>(null)
  const [cycles, setCycles] = useState<BillingCycle[] | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [loading, setLoading] = useState(true)

  useEffect(() => {
    if (!token) {
      return
    }
    let active = true
    setLoading(true)
    const canSeeBilling = canOpenSection(profile?.role, 'billing')
    void (async () => {
      try {
        const next = await getDashboard(token)
        const nextCycles = canSeeBilling ? await getBillingCycles(token) : null
        if (active) {
          setSummary(next)
          setCycles(nextCycles)
          setError(null)
        }
      } catch {
        if (active) {
          setSummary(null)
          setCycles(null)
          setError('The dashboard could not be loaded.')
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
  }, [token, profile?.role])

  const maxDay = Math.max(1, ...(summary?.days.map((day) => day.count) ?? [1]))

  return (
    <section className="page">
      <OpsSectionHeader
        title="Dashboard"
        subtitle="Readings received, meters not reporting, and flagged usage for this water company."
        viewOnly={isViewOnly(profile?.role, 'dashboard')}
        roleLabel={roleLabel(profile?.role)}
      />
      {error ? (
        <p className="error" role="alert">
          {error}
        </p>
      ) : null}
      {loading ? <p className="hint">Loading…</p> : null}
      {summary ? (
        <>
          <div className="tiles">
            <div className="tile">
              <p className="hint">Readings received today</p>
              <strong>
                {summary.readingsReceivedToday} / {summary.installedMeters}
              </strong>
              <p className="hint">
                {summary.lorawanToday} LoRaWAN · {summary.otherToday} other
              </p>
            </div>
            <div className="tile">
              <p className="hint">Meters not reporting</p>
              <strong>{summary.metersNotReporting}</strong>
              <p className="hint">No reading in 48 hours</p>
            </div>
            <div className="tile">
              <p className="hint">Leak / high-usage alerts</p>
              <strong>{summary.leakAlerts}</strong>
              <p className="hint">Flagged readings this cycle</p>
            </div>
          </div>
          <div className="dash-panels">
            <div className="panel">
              <div className="panel-head">
                <h2>Needs attention</h2>
                <Link to={opsPaths.meters}>Open meters</Link>
              </div>
              {summary.attention.length === 0 ? <p className="hint">No meters need attention.</p> : null}
              {summary.attention.length > 0 ? (
                <ul className="attention-list">
                  {summary.attention.map((item) => (
                    <li key={`${item.kind}-${item.serviceLocationId}`}>
                      <span>
                        <Link to={opsPaths.location(item.serviceLocationId)}>{item.locationCode}</Link>{' '}
                        <span className="muted">
                          {formatAddress(item.streetAddress, item.unit, item.city, item.state, item.zip)}
                        </span>
                        <span className="hint"> · {item.detail}</span>
                      </span>
                      <span className={item.kind === 'leak' ? 'flag' : 'tag'}>{item.tag}</span>
                    </li>
                  ))}
                </ul>
              ) : null}
            </div>
            {canOpenSection(profile?.role, 'billing') ? (
              <div className="panel">
                <div className="panel-head">
                  <h2>Billing snapshot</h2>
                  <Link to={opsPaths.billing}>Open billing</Link>
                </div>
                <ul className="attention-list">
                  <li>
                    <span>{cycles?.[0]?.name ?? 'Current cycle'}</span>
                    <span>{cycles?.[0]?.status ?? 'Open'}</span>
                  </li>
                  <li>
                    <span>Invoices paid last cycle</span>
                    <span>None</span>
                  </li>
                  <li>
                    <span>Past due over 30 days</span>
                    <span>None</span>
                  </li>
                </ul>
              </div>
            ) : null}
          </div>
          <div className="panel">
            <div className="panel-head">
              <h2>Readings received per day, last 7 days</h2>
            </div>
            <div className="bars">
              {summary.days.map((day, index) => (
                <div className="bar" key={day.date}>
                  <div>{day.count}</div>
                  <div
                    className={index === summary.days.length - 1 ? 'col now' : 'col'}
                    style={{ height: `${Math.round((day.count / maxDay) * 70)}px` }}
                  />
                  <div className="hint">{dayLabel(day.date)}</div>
                </div>
              ))}
            </div>
          </div>
        </>
      ) : null}
    </section>
  )
}
