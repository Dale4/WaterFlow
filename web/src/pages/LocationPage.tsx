import { useEffect, useState, type FormEvent } from 'react'
import { Link, useParams } from 'react-router'
import {
  directoryErrorMessage,
  emptyToNull,
  formatAddress,
  formatReading,
  formatWhen,
  getServiceLocation,
  updateServiceLocation,
  type MeterInstallationHistory,
  type ServiceLocationDetail,
  type ServiceLocationInput,
} from '../api/directory.ts'
import { useAuth } from '../auth/auth-context.ts'
import { canOpenSection, canWriteCustomers, canWriteMeters } from '../auth/roles.ts'
import { opsPaths } from '../ops/paths.ts'
import { Field } from './Field.tsx'
import { LocationReadings } from './LocationReadings.tsx'
import { RecordAuditHistory } from './RecordAuditHistory.tsx'
import { ResultTable } from './ResultTable.tsx'

type LocationForm = {
  locationCode: string
  locationType: string
  status: string
  streetAddress: string
  unit: string
  city: string
  state: string
  zip: string
  apn: string
  route: string
}

function toForm(location: ServiceLocationDetail): LocationForm {
  return {
    locationCode: location.locationCode,
    locationType: location.locationType,
    status: location.status,
    streetAddress: location.streetAddress ?? '',
    unit: location.unit ?? '',
    city: location.city ?? '',
    state: location.state ?? '',
    zip: location.zip ?? '',
    apn: location.apn ?? '',
    route: location.route ?? '',
  }
}

function currentMeter(installations: MeterInstallationHistory[] | undefined) {
  return (installations ?? []).find((installation) => installation.endAt == null) ?? null
}

function replacedMeters(installations: MeterInstallationHistory[] | undefined) {
  return (installations ?? []).filter((installation) => installation.endAt != null)
}

function toInput(form: LocationForm): ServiceLocationInput {
  return {
    locationCode: form.locationCode.trim(),
    locationType: form.locationType.trim(),
    status: form.status.trim(),
    streetAddress: emptyToNull(form.streetAddress),
    unit: emptyToNull(form.unit),
    city: emptyToNull(form.city),
    state: emptyToNull(form.state),
    zip: emptyToNull(form.zip),
    apn: emptyToNull(form.apn),
    route: emptyToNull(form.route),
  }
}

export function LocationPage() {
  const { locationId } = useParams()
  const id = Number(locationId)
  const missing = !Number.isInteger(id) || id <= 0
  const { session, profile } = useAuth()
  const token = session?.token ?? ''
  const canEdit = canWriteCustomers(profile?.role)
  const canEnterReading = canWriteMeters(profile?.role)
  const canSeeAudit = canOpenSection(profile?.role, 'audit')
  const [detail, setDetail] = useState<ServiceLocationDetail | null>(null)
  const [form, setForm] = useState<LocationForm | null>(null)
  const [loading, setLoading] = useState(true)
  const [pending, setPending] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const [notice, setNotice] = useState<string | null>(null)

  useEffect(() => {
    if (missing) {
      setLoading(false)
      setDetail(null)
      setForm(null)
      setError('This service location was not found.')
      return
    }

    let active = true
    setLoading(true)
    setError(null)
    setNotice(null)
    void (async () => {
      try {
        const next = await getServiceLocation(token, id)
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
        setError(directoryErrorMessage(caught, 'This service location was not found.'))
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

  function assign<K extends keyof LocationForm>(key: K, value: LocationForm[K]) {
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
      const saved = await updateServiceLocation(token, id, toInput(form))
      setDetail(saved)
      setForm(toForm(saved))
      setNotice('Saved.')
    } catch (caught) {
      setError(directoryErrorMessage(caught, 'This service location was not found.'))
    } finally {
      setPending(false)
    }
  }

  const title = detail
    ? formatAddress(detail.streetAddress, detail.unit, null, null, null)
    : 'Service location'
  const heading = title === '—' ? (detail?.locationCode ?? 'Service location') : title

  return (
    <section className="page">
      <Link className="back" to={opsPaths.locations}>
        Service locations
      </Link>
      <h1>{heading}</h1>
      <p className="lede">{detail ? detail.locationCode : 'Service location details'}</p>
      {detail && canEdit ? (
        <p>
          <Link to={`${opsPaths.transfer}?location=${detail.id}`}>Transfer, start, or stop service</Link>
        </p>
      ) : null}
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
              label="Location number"
              value={form.locationCode}
              required
              readOnly={!canEdit}
              onChange={(value) => assign('locationCode', value)}
            />
            <Field
              label="Location type"
              value={form.locationType}
              required
              readOnly={!canEdit}
              onChange={(value) => assign('locationType', value)}
            />
            <Field
              label="Status"
              value={form.status}
              required
              readOnly={!canEdit}
              onChange={(value) => assign('status', value)}
            />
            <Field
              label="Route"
              value={form.route}
              readOnly={!canEdit}
              onChange={(value) => assign('route', value)}
            />
            <Field
              label="Street address"
              value={form.streetAddress}
              readOnly={!canEdit}
              onChange={(value) => assign('streetAddress', value)}
            />
            <Field label="Unit" value={form.unit} readOnly={!canEdit} onChange={(value) => assign('unit', value)} />
            <Field label="City" value={form.city} readOnly={!canEdit} onChange={(value) => assign('city', value)} />
            <Field
              label="State"
              value={form.state}
              readOnly={!canEdit}
              onChange={(value) => assign('state', value)}
            />
            <Field label="ZIP" value={form.zip} readOnly={!canEdit} onChange={(value) => assign('zip', value)} />
            <Field label="APN" value={form.apn} readOnly={!canEdit} onChange={(value) => assign('apn', value)} />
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
          <LocationReadings locationId={id} token={token} canWrite={canEnterReading} />
          <section className="record-section">
            <h2>Who pays now</h2>
            {detail.currentAccount ? (
              <dl>
                <div>
                  <dt>Account</dt>
                  <dd>
                    <Link to={opsPaths.account(detail.currentAccount.accountId)}>{detail.currentAccount.name}</Link>
                    <span className="muted"> {detail.currentAccount.accountNumber}</span>
                  </dd>
                </div>
                <div>
                  <dt>Since</dt>
                  <dd>{formatWhen(detail.currentAccount.startDate)}</dd>
                </div>
                <div>
                  <dt>Start reading</dt>
                  <dd>{formatReading(detail.currentAccount.startReading)}</dd>
                </div>
              </dl>
            ) : (
              <p className="hint">No account pays for this location right now.</p>
            )}
          </section>
          <section className="record-section">
            <h2>Past accounts</h2>
            <p className="hint">Earlier account services for this location. Usage history stays with the service location.</p>
            {detail.pastAccounts.length === 0 ? (
              <p className="hint">No earlier accounts.</p>
            ) : (
              <ResultTable
                columns={['Account', 'From', 'Start reading', 'To', 'End reading']}
                rows={detail.pastAccounts.map((account) => ({
                  key: `${account.accountId}-${account.startDate}`,
                  cells: [
                    <Link key={account.accountId} to={opsPaths.account(account.accountId)}>
                      {account.name} <span className="muted">{account.accountNumber}</span>
                    </Link>,
                    formatWhen(account.startDate),
                    formatReading(account.startReading),
                    formatWhen(account.endDate),
                    formatReading(account.endReading),
                  ],
                }))}
              />
            )}
          </section>
          <section className="record-section">
            <h2>Meters</h2>
            <p className="hint">Usage history stays with the service location.</p>
            {currentMeter(detail.meterInstallations) ? (
              <dl>
                <div>
                  <dt>Current meter</dt>
                  <dd>{currentMeter(detail.meterInstallations)?.serialNo}</dd>
                </div>
                <div>
                  <dt>Installed</dt>
                  <dd>{formatWhen(currentMeter(detail.meterInstallations)?.startAt)}</dd>
                </div>
                <div>
                  <dt>Install reading</dt>
                  <dd>{formatReading(currentMeter(detail.meterInstallations)?.installReading)}</dd>
                </div>
              </dl>
            ) : (
              <p className="hint">No meter is installed at this location.</p>
            )}
            {replacedMeters(detail.meterInstallations).length === 0 ? (
              <p className="hint">No earlier meters.</p>
            ) : (
              <>
                <h3>Meter replacements</h3>
                <ResultTable
                  columns={['Meter', 'From', 'Install reading', 'To', 'Final reading']}
                  rows={replacedMeters(detail.meterInstallations).map((meter) => ({
                    key: String(meter.id),
                    cells: [
                      meter.serialNo,
                      formatWhen(meter.startAt),
                      formatReading(meter.installReading),
                      formatWhen(meter.endAt),
                      formatReading(meter.finalReading),
                    ],
                  }))}
                />
              </>
            )}
          </section>
          {canSeeAudit ? (
            <RecordAuditHistory
              token={token}
              query={{ serviceLocationId: id }}
              reloadKey={`${detail.id}-${notice ?? ''}`}
            />
          ) : null}
        </>
      ) : null}
    </section>
  )
}
