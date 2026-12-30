import { useEffect, useState } from 'react'
import { NavLink, useParams } from 'react-router'
import {
  getBillingCycles,
  getBillingDelinquencies,
  getBillingInvoices,
  getBillingPayments,
  getBillingRates,
  type BillingCycle,
  type BillingRate,
} from '../api/billing.ts'
import { useAuth } from '../auth/auth-context.ts'
import { isViewOnly, roleLabel } from '../auth/roles.ts'
import { opsPaths } from '../ops/paths.ts'
import { OpsSectionHeader } from './OpsSectionHeader.tsx'
import { ResultTable } from './ResultTable.tsx'

const tabs = [
  { id: 'cycles', label: 'Billing cycles' },
  { id: 'rates', label: 'Rates' },
  { id: 'invoices', label: 'Invoices' },
  { id: 'payments', label: 'Payments' },
  { id: 'delinquencies', label: 'Delinquencies' },
] as const

type TabId = (typeof tabs)[number]['id']

export function OpsBillingPage() {
  const { session, profile } = useAuth()
  const token = session?.token ?? ''
  const { tab } = useParams()
  const current: TabId = tabs.some((item) => item.id === tab) ? (tab as TabId) : 'cycles'
  const [cycles, setCycles] = useState<BillingCycle[] | null>(null)
  const [rates, setRates] = useState<BillingRate[] | null>(null)
  const [invoices, setInvoices] = useState<unknown[] | null>(null)
  const [payments, setPayments] = useState<unknown[] | null>(null)
  const [delinquencies, setDelinquencies] = useState<unknown[] | null>(null)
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
        const [nextCycles, nextRates, nextInvoices, nextPayments, nextDelinquencies] = await Promise.all([
          getBillingCycles(token),
          getBillingRates(token),
          getBillingInvoices(token),
          getBillingPayments(token),
          getBillingDelinquencies(token),
        ])
        if (!active) {
          return
        }
        setCycles(nextCycles)
        setRates(nextRates)
        setInvoices(nextInvoices)
        setPayments(nextPayments)
        setDelinquencies(nextDelinquencies)
        setError(null)
      } catch {
        if (active) {
          setError('Billing could not be loaded.')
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
  }, [token])

  return (
    <section className="page">
      <OpsSectionHeader
        title="Billing"
        subtitle="Cycles, rates, invoices, payments, and delinquencies."
        viewOnly={isViewOnly(profile?.role, 'billing')}
        roleLabel={roleLabel(profile?.role)}
      />
      <div className="ops-tabs">
        {tabs.map((item) => (
          <NavLink key={item.id} to={opsPaths.billingTab(item.id)} className={current === item.id ? 'active' : undefined}>
            {item.label}
          </NavLink>
        ))}
      </div>
      {error ? (
        <p className="error" role="alert">
          {error}
        </p>
      ) : null}
      {loading ? <p className="hint">Loading…</p> : null}
      {current === 'cycles' && cycles ? (
        cycles.length === 0 ? (
          <p className="hint">No billing cycles yet.</p>
        ) : (
          <ResultTable
            columns={['Cycle', 'Read window', 'Readings ready', 'Status', 'Invoices']}
            rows={cycles.map((cycle) => ({
              key: cycle.name,
              cells: [cycle.name, cycle.readWindow, cycle.readingsReady, cycle.status, cycle.invoices ?? '—'],
            }))}
          />
        )
      ) : null}
      {current === 'rates' && rates ? (
        <>
          {rates.length === 0 ? (
            <p className="hint">No rate schedule is stored for this water company yet.</p>
          ) : (
            <>
              <ResultTable
                columns={['Rate item', 'Amount', 'Effective']}
                rows={rates.map((rate) => ({
                  key: rate.item,
                  cells: [rate.item, rate.amount ?? 'Not set', rate.effective ?? '—'],
                }))}
              />
              <p className="hint">One unit is 100 cubic feet. Late fee and due date are not set.</p>
            </>
          )}
        </>
      ) : null}
      {current === 'invoices' && invoices ? (
        <>
          <ResultTable columns={['Invoice', 'Account', 'Customer', 'Usage', 'Amount', 'Status']} rows={[]} />
          <p className="hint">No invoices yet.</p>
        </>
      ) : null}
      {current === 'payments' && payments ? (
        <>
          <ResultTable columns={['Date', 'Account', 'Method', 'Amount', 'Recorded by']} rows={[]} />
          <p className="hint">No payments yet.</p>
        </>
      ) : null}
      {current === 'delinquencies' && delinquencies ? (
        <>
          <ResultTable columns={['Account', 'Customer', 'Past due', 'Days late', 'Last notice']} rows={[]} />
          <p className="hint">No delinquencies yet.</p>
        </>
      ) : null}
    </section>
  )
}
