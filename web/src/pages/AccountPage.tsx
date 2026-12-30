import { useEffect, useState, type FormEvent } from 'react'
import { Link, useParams } from 'react-router'
import {
  directoryErrorMessage,
  emptyToNull,
  formatAddress,
  formatReading,
  formatWhen,
  getAccount,
  updateAccount,
  type AccountDetail,
  type AccountInput,
  type AccountLocationLink,
} from '../api/directory.ts'
import { useAuth } from '../auth/auth-context.ts'
import { canOpenSection, canWriteCustomers } from '../auth/roles.ts'
import { opsPaths } from '../ops/paths.ts'
import { Field } from './Field.tsx'
import { RecordAuditHistory } from './RecordAuditHistory.tsx'
import { ResultTable } from './ResultTable.tsx'

type AccountForm = {
  accountNumber: string
  name: string
  accountType: string
  mailingAddress: string
  mailingCity: string
  mailingState: string
  mailingZip: string
  phone: string
  email: string
  billingPreference: string
  status: string
  openedDate: string
  closedDate: string
}

function toForm(account: AccountDetail): AccountForm {
  return {
    accountNumber: account.accountNumber,
    name: account.name,
    accountType: account.accountType ?? '',
    mailingAddress: account.mailingAddress ?? '',
    mailingCity: account.mailingCity ?? '',
    mailingState: account.mailingState ?? '',
    mailingZip: account.mailingZip ?? '',
    phone: account.phone ?? '',
    email: account.email ?? '',
    billingPreference: account.billingPreference ?? '',
    status: account.status,
    openedDate: account.openedDate ?? '',
    closedDate: account.closedDate ?? '',
  }
}

function historyLines(location: AccountLocationLink) {
  const lines: string[] = []
  const started = `Service started ${formatWhen(location.startDate)} at reading ${formatReading(location.startReading)}`
  if (location.previousAccount) {
    lines.push(
      `${started} at ${location.locationCode}, transferred from ${location.previousAccount.name} (${location.previousAccount.accountNumber}).`,
    )
  } else {
    lines.push(`${started} at ${location.locationCode}.`)
  }
  if (location.endDate && location.nextAccount) {
    lines.push(
      `Transferred to ${location.nextAccount.name} (${location.nextAccount.accountNumber}) on ${formatWhen(location.endDate)} at reading ${formatReading(location.endReading)}.`,
    )
  } else if (location.endDate) {
    lines.push(`Service stopped ${formatWhen(location.endDate)} at reading ${formatReading(location.endReading)}.`)
  }
  return lines
}

function toInput(form: AccountForm): AccountInput {
  return {
    accountNumber: form.accountNumber.trim(),
    name: form.name.trim(),
    accountType: emptyToNull(form.accountType),
    mailingAddress: emptyToNull(form.mailingAddress),
    mailingCity: emptyToNull(form.mailingCity),
    mailingState: emptyToNull(form.mailingState),
    mailingZip: emptyToNull(form.mailingZip),
    phone: emptyToNull(form.phone),
    email: emptyToNull(form.email),
    billingPreference: emptyToNull(form.billingPreference),
    status: form.status.trim(),
    openedDate: form.openedDate || null,
    closedDate: form.closedDate || null,
  }
}

export function AccountPage() {
  const { accountId } = useParams()
  const id = Number(accountId)
  const missing = !Number.isInteger(id) || id <= 0
  const { session, profile } = useAuth()
  const token = session?.token ?? ''
  const canEdit = canWriteCustomers(profile?.role)
  const canSeeAudit = canOpenSection(profile?.role, 'audit')
  const [detail, setDetail] = useState<AccountDetail | null>(null)
  const [form, setForm] = useState<AccountForm | null>(null)
  const [loading, setLoading] = useState(true)
  const [pending, setPending] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const [notice, setNotice] = useState<string | null>(null)

  useEffect(() => {
    if (missing) {
      setLoading(false)
      setDetail(null)
      setForm(null)
      setError('This account was not found.')
      return
    }

    let active = true
    setLoading(true)
    setError(null)
    setNotice(null)
    void (async () => {
      try {
        const next = await getAccount(token, id)
        if (!active) {
          return
        }
        setDetail(next)
        setForm(toForm(next))
      } catch (caught) {
        if (!active) {
          return
        }
        setDetail(null)
        setForm(null)
        setError(directoryErrorMessage(caught, 'This account was not found.'))
      } finally {
        if (active) {
          setLoading(false)
        }
      }
    })()

    return () => {
      active = false
    }
  }, [token, id, missing])

  function assign<K extends keyof AccountForm>(key: K, value: AccountForm[K]) {
    setNotice(null)
    setError(null)
    setForm((current) => (current ? { ...current, [key]: value } : current))
  }

  async function onSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!canEdit || !form) {
      return
    }
    setPending(true)
    setError(null)
    setNotice(null)
    try {
      const saved = await updateAccount(token, id, toInput(form))
      setDetail(saved)
      setForm(toForm(saved))
      setNotice('Saved.')
    } catch (caught) {
      setError(directoryErrorMessage(caught, 'This account was not found.'))
    } finally {
      setPending(false)
    }
  }

  return (
    <section className="page">
      <Link className="back" to={opsPaths.accounts}>
        Accounts
      </Link>
      <h1>{detail?.name ?? 'Account'}</h1>
      <p className="lede">{detail ? detail.accountNumber : 'Account details'}</p>
      {loading ? <p className="hint">Loading…</p> : null}
      {error && !form ? (
        <p className="error" role="alert">
          {error}
        </p>
      ) : null}
      {detail && form ? (
        <>
          <form className="record" autoComplete="off" onSubmit={onSubmit}>
            {canEdit ? null : <p className="hint wide">This sign-in can view this record.</p>}
            <Field
              label="Account number"
              value={form.accountNumber}
              required
              readOnly={!canEdit}
              onChange={(value) => assign('accountNumber', value)}
            />
            <Field
              label="Name"
              value={form.name}
              required
              readOnly={!canEdit}
              onChange={(value) => assign('name', value)}
            />
            <Field
              label="Status"
              value={form.status}
              required
              readOnly={!canEdit}
              onChange={(value) => assign('status', value)}
            />
            <Field
              label="Account type"
              value={form.accountType}
              readOnly={!canEdit}
              onChange={(value) => assign('accountType', value)}
            />
            <Field
              label="Mailing address"
              value={form.mailingAddress}
              wide
              readOnly={!canEdit}
              onChange={(value) => assign('mailingAddress', value)}
            />
            <Field
              label="City"
              value={form.mailingCity}
              readOnly={!canEdit}
              onChange={(value) => assign('mailingCity', value)}
            />
            <Field
              label="State"
              value={form.mailingState}
              readOnly={!canEdit}
              onChange={(value) => assign('mailingState', value)}
            />
            <Field
              label="ZIP"
              value={form.mailingZip}
              readOnly={!canEdit}
              onChange={(value) => assign('mailingZip', value)}
            />
            <Field
              label="Phone"
              value={form.phone}
              readOnly={!canEdit}
              onChange={(value) => assign('phone', value)}
            />
            <Field
              label="Email"
              value={form.email}
              readOnly={!canEdit}
              onChange={(value) => assign('email', value)}
            />
            <Field
              label="Billing preference"
              value={form.billingPreference}
              readOnly={!canEdit}
              onChange={(value) => assign('billingPreference', value)}
            />
            <Field
              label="Opened"
              type="date"
              value={form.openedDate}
              readOnly={!canEdit}
              onChange={(value) => assign('openedDate', value)}
            />
            <Field
              label="Closed"
              type="date"
              value={form.closedDate}
              readOnly={!canEdit}
              onChange={(value) => assign('closedDate', value)}
            />
            {canEdit ? (
              <div className="form-actions">
                <button type="submit" disabled={pending}>
                  {pending ? 'Saving…' : 'Save'}
                </button>
                {notice ? (
                  <p className="saved" role="status">
                    {notice}
                  </p>
                ) : null}
              </div>
            ) : null}
            {error ? (
              <p className="error wide" role="alert">
                {error}
              </p>
            ) : null}
          </form>
          <section className="record-section">
            <h2>Locations</h2>
            <p className="hint">Locations linked to this account. Now means this account currently pays for that location.</p>
            {detail.locations.length === 0 ? (
              <p className="hint">No locations are linked to this account.</p>
            ) : (
              <ResultTable
                columns={['Number', 'Address', 'Status', 'From', 'Through']}
                rows={detail.locations.map((location) => ({
                  key: `${location.serviceLocationId}-${location.startDate}`,
                  cells: [
                    <Link key={location.serviceLocationId} to={opsPaths.location(location.serviceLocationId)}>
                      {location.locationCode}
                    </Link>,
                    formatAddress(
                      location.streetAddress,
                      location.unit,
                      location.city,
                      location.state,
                      location.zip,
                    ),
                    location.status,
                    formatWhen(location.startDate),
                    location.endDate ? formatWhen(location.endDate) : <span className="now">Now</span>,
                  ],
                }))}
              />
            )}
          </section>
          <section className="record-section">
            <h2>History</h2>
            <p className="hint">Usage history stays with the service location.</p>
            {detail.locations.length === 0 ? (
              <p className="hint">No service history for this account.</p>
            ) : (
              <ul className="history-list">
                {detail.locations.flatMap((location) =>
                  historyLines(location).map((line) => (
                    <li key={`${location.serviceLocationId}-${location.startDate}-${line}`}>
                      <Link to={opsPaths.location(location.serviceLocationId)}>{location.locationCode}</Link> {line}
                    </li>
                  )),
                )}
              </ul>
            )}
          </section>
          {canSeeAudit ? (
            <RecordAuditHistory token={token} query={{ accountId: id }} reloadKey={`${detail.id}-${notice ?? ''}`} />
          ) : null}
        </>
      ) : null}
    </section>
  )
}
