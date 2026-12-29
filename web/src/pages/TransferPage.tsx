import { useEffect, useState, type FormEvent, type KeyboardEvent, type ReactNode } from 'react'
import { Link, useSearchParams } from 'react-router'
import {
  changeService,
  directoryErrorMessage,
  emptyToNull,
  formatAddress,
  formatWhen,
  getServiceLocation,
  listAccounts,
  listServiceLocations,
  type AccountListItem,
  type NewAccountInput,
  type ServiceAction,
  type ServiceChangeResponse,
  type ServiceLocationDetail,
  type ServiceLocationListItem,
} from '../api/directory.ts'
import { useAuth } from '../auth/auth-context.ts'
import { opsPaths } from '../ops/paths.ts'
import { Field } from './Field.tsx'
import { useDirectoryList } from './useDirectoryList.ts'

type AccountMode = 'existing' | 'new'

type NewAccountForm = {
  accountNumber: string
  name: string
  mailingAddress: string
  mailingCity: string
  mailingState: string
  mailingZip: string
  phone: string
  email: string
}

const emptyAccount: NewAccountForm = {
  accountNumber: '',
  name: '',
  mailingAddress: '',
  mailingCity: '',
  mailingState: '',
  mailingZip: '',
  phone: '',
  email: '',
}

function defaultAction(location: ServiceLocationDetail): ServiceAction {
  return location.currentAccount ? 'transfer' : 'start'
}

function parseReading(value: string) {
  const trimmed = value.trim()
  if (!/^-?\d+(\.\d+)?$/.test(trimmed)) {
    return null
  }
  return Number(trimmed)
}

function savedMessage(result: ServiceChangeResponse) {
  const party = result.current ?? result.previous
  const when = formatWhen(party?.at)
  const reading = party?.reading
  if (result.action === 'stop' && result.previous) {
    return `Service stopped. ${result.previous.name} (${result.previous.accountNumber}) stopped paying for ${result.locationCode} on ${when} at reading ${reading}.`
  }
  if (result.action === 'start' && result.current) {
    return `Service started. ${result.current.name} (${result.current.accountNumber}) pays for ${result.locationCode} from ${when} at reading ${reading}.`
  }
  if (result.previous && result.current) {
    return `Service transferred. ${result.previous.name} stopped paying for ${result.locationCode}, and ${result.current.name} (${result.current.accountNumber}) pays from ${when} at reading ${reading}.`
  }
  return 'Saved.'
}

function blockEnter(event: KeyboardEvent<HTMLInputElement>) {
  if (event.key === 'Enter') {
    event.preventDefault()
  }
}

export function TransferPage() {
  const [params] = useSearchParams()
  const presetValue = Number(params.get('location'))
  const preset = Number.isInteger(presetValue) && presetValue > 0 ? presetValue : null
  const { session } = useAuth()
  const token = session?.token ?? ''
  const [locationQuery, setLocationQuery] = useState('')
  const [picked, setPicked] = useState<ServiceLocationDetail | null>(null)
  const [action, setAction] = useState<ServiceAction>('transfer')
  const [accountMode, setAccountMode] = useState<AccountMode>('existing')
  const [accountQuery, setAccountQuery] = useState('')
  const [selectedAccount, setSelectedAccount] = useState<AccountListItem | null>(null)
  const [newAccount, setNewAccount] = useState(emptyAccount)
  const [moveDate, setMoveDate] = useState('')
  const [reading, setReading] = useState('')
  const [pending, setPending] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const [notice, setNotice] = useState<string | null>(null)

  const locations = useDirectoryList(token, locationQuery, listServiceLocations, picked === null && token !== '')
  const needsAccount = action !== 'stop'
  const accounts = useDirectoryList(
    token,
    accountQuery,
    listAccounts,
    picked !== null && needsAccount && accountMode === 'existing' && selectedAccount === null && token !== '',
  )

  useEffect(() => {
    if (preset === null || token === '') {
      return
    }
    let active = true
    void (async () => {
      try {
        const location = await getServiceLocation(token, preset)
        if (!active) {
          return
        }
        setPicked(location)
        setAction(defaultAction(location))
        setError(null)
      } catch (caught) {
        if (!active) {
          return
        }
        setError(directoryErrorMessage(caught, 'This service location was not found.'))
      }
    })()
    return () => {
      active = false
    }
  }, [preset, token])

  function chooseLocation(location: ServiceLocationDetail) {
    setPicked(location)
    setAction(defaultAction(location))
    setSelectedAccount(null)
    setAccountMode('existing')
    setReading('')
    setNotice(null)
    setError(null)
  }

  async function selectLocation(row: ServiceLocationListItem) {
    try {
      const location = await getServiceLocation(token, row.id)
      chooseLocation(location)
    } catch (caught) {
      setError(directoryErrorMessage(caught, 'This service location was not found.'))
    }
  }

  function assignAccount<K extends keyof NewAccountForm>(key: K, value: NewAccountForm[K]) {
    setNotice(null)
    setError(null)
    setNewAccount((current) => ({ ...current, [key]: value }))
  }

  async function onSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!picked) {
      setError('Choose a service location.')
      return
    }
    const parsedReading = parseReading(reading)
    if (!moveDate) {
      setError('Enter the date.')
      return
    }
    if (parsedReading === null) {
      setError('Enter the meter reading.')
      return
    }

    let accountId: number | null = null
    let created: NewAccountInput | null = null
    if (needsAccount) {
      if (accountMode === 'existing') {
        if (!selectedAccount) {
          setError('Choose an account, or create a new one.')
          return
        }
        accountId = selectedAccount.id
      } else if (!newAccount.accountNumber.trim() || !newAccount.name.trim()) {
        setError('Account number and name are required.')
        return
      } else {
        created = {
          accountNumber: newAccount.accountNumber.trim(),
          name: newAccount.name.trim(),
          mailingAddress: emptyToNull(newAccount.mailingAddress),
          mailingCity: emptyToNull(newAccount.mailingCity),
          mailingState: emptyToNull(newAccount.mailingState),
          mailingZip: emptyToNull(newAccount.mailingZip),
          phone: emptyToNull(newAccount.phone),
          email: emptyToNull(newAccount.email),
        }
      }
    }

    setPending(true)
    setError(null)
    setNotice(null)
    try {
      const saved = await changeService(token, {
        serviceLocationId: picked.id,
        action,
        accountId,
        newAccount: created,
        moveDate,
        reading: parsedReading,
      })
      setNotice(savedMessage(saved))
      setSelectedAccount(null)
      setNewAccount(emptyAccount)
      setReading('')
      try {
        const refreshed = await getServiceLocation(token, picked.id)
        setPicked(refreshed)
        setAction(defaultAction(refreshed))
      } catch {
        // The service change is already saved.
      }
    } catch (caught) {
      setError(directoryErrorMessage(caught, 'This service location was not found.'))
    } finally {
      setPending(false)
    }
  }

  const hasPayer = Boolean(picked?.currentAccount)
  const pickedAddress = picked
    ? formatAddress(picked.streetAddress, picked.unit, picked.city, picked.state, picked.zip)
    : ''
  const dateLabel = action === 'start' ? 'Start date' : action === 'stop' ? 'Stop date' : 'Move date'
  const readingHint =
    action === 'transfer'
      ? 'This reading closes the current service and opens the next one.'
      : action === 'stop'
        ? 'Final reading for the account that pays now.'
        : 'Reading at the start of service.'

  return (
    <section className="page">
      <h1>Transfer service</h1>
      <p className="lede">
        When a house sells or a renter changes, close the account that pays now and open the next one on the same date
        and meter reading. This screen also starts service where no one pays, or stops service.
      </p>
      <form className="record stack" autoComplete="off" onSubmit={onSubmit}>
        <div>
          {picked ? null : (
            <label>
              Service location
              <input
                type="search"
                value={locationQuery}
                placeholder="Number, name, or address"
                autoComplete="off"
                onKeyDown={blockEnter}
                onChange={(event) => {
                  setLocationQuery(event.target.value)
                  setNotice(null)
                }}
              />
            </label>
          )}
          {picked ? (
            <div className="selected">
              <div>
                <strong>
                  {picked.locationCode}
                  {pickedAddress === '—' ? '' : ` — ${pickedAddress}`}
                </strong>
                <p>
                  {picked.currentAccount ? (
                    <>
                      Pays now:{' '}
                      <Link to={opsPaths.account(picked.currentAccount.accountId)}>{picked.currentAccount.name}</Link>
                      <span className="muted"> {picked.currentAccount.accountNumber}</span>
                      {` since ${formatWhen(picked.currentAccount.startDate)}`}
                    </>
                  ) : (
                    'No account pays for this location now.'
                  )}
                </p>
              </div>
              <button
                type="button"
                className="secondary"
                onClick={() => {
                  setPicked(null)
                  setNotice(null)
                  setError(null)
                }}
              >
                Change
              </button>
            </div>
          ) : (
            <PickList
              loading={locations.loading}
              error={locations.error}
              rows={locations.rows}
              empty="No service locations yet."
              render={(row) => (
                <button key={row.id} type="button" className="secondary" onClick={() => void selectLocation(row)}>
                  <strong>{row.locationCode}</strong> {formatAddress(row.streetAddress, row.unit, row.city, row.state, row.zip)}
                  <span className="muted">
                    {row.accountName ? ` Pays now: ${row.accountName}` : ' No one pays now'}
                  </span>
                </button>
              )}
            />
          )}
        </div>

        {picked ? (
          <>
            <fieldset className="choice-group">
              <legend>What changed</legend>
              <div className="tabs" role="tablist" aria-label="What changed">
                <button
                  type="button"
                  aria-selected={action === 'transfer'}
                  disabled={!hasPayer}
                  onClick={() => setAction('transfer')}
                >
                  Transfer
                </button>
                <button
                  type="button"
                  aria-selected={action === 'start'}
                  disabled={hasPayer}
                  onClick={() => setAction('start')}
                >
                  Start
                </button>
                <button
                  type="button"
                  aria-selected={action === 'stop'}
                  disabled={!hasPayer}
                  onClick={() => setAction('stop')}
                >
                  Stop
                </button>
              </div>
            </fieldset>

            {needsAccount ? (
              <div>
                <div className="tabs" role="tablist" aria-label="Account">
                  <button
                    type="button"
                    aria-selected={accountMode === 'existing'}
                    onClick={() => setAccountMode('existing')}
                  >
                    Existing account
                  </button>
                  <button type="button" aria-selected={accountMode === 'new'} onClick={() => setAccountMode('new')}>
                    New account
                  </button>
                </div>
                {accountMode === 'existing' ? (
                  selectedAccount ? (
                    <div className="selected">
                      <div>
                        <strong>{selectedAccount.name}</strong>
                        <p className="muted">{selectedAccount.accountNumber}</p>
                      </div>
                      <button type="button" className="secondary" onClick={() => setSelectedAccount(null)}>
                        Change
                      </button>
                    </div>
                  ) : (
                    <>
                      <label>
                        Find an account
                        <input
                          type="search"
                          value={accountQuery}
                          placeholder="Number, name, or address"
                          autoComplete="off"
                          onKeyDown={blockEnter}
                          onChange={(event) => setAccountQuery(event.target.value)}
                        />
                      </label>
                      <PickList
                        loading={accounts.loading}
                        error={accounts.error}
                        rows={accounts.rows}
                        empty="No accounts yet."
                        render={(row) => {
                          const current = row.id === picked.currentAccount?.accountId
                          return (
                            <button
                              key={row.id}
                              type="button"
                              className="secondary"
                              disabled={current}
                              onClick={() => {
                                setSelectedAccount(row)
                                setError(null)
                              }}
                            >
                              <strong>{row.name}</strong> <span className="muted">{row.accountNumber}</span>
                              {current ? <span className="muted"> Pays now</span> : null}
                            </button>
                          )
                        }}
                      />
                    </>
                  )
                ) : (
                  <>
                    <p className="hint">The new account is saved as Active, opened on the date below.</p>
                    <Field
                      label="Account number"
                      value={newAccount.accountNumber}
                      required
                      readOnly={false}
                      onChange={(value) => assignAccount('accountNumber', value)}
                    />
                    <Field
                      label="Name"
                      value={newAccount.name}
                      required
                      readOnly={false}
                      onChange={(value) => assignAccount('name', value)}
                    />
                    <Field
                      label="Mailing address"
                      value={newAccount.mailingAddress}
                      readOnly={false}
                      onChange={(value) => assignAccount('mailingAddress', value)}
                    />
                    <Field
                      label="City"
                      value={newAccount.mailingCity}
                      readOnly={false}
                      onChange={(value) => assignAccount('mailingCity', value)}
                    />
                    <Field
                      label="State"
                      value={newAccount.mailingState}
                      readOnly={false}
                      onChange={(value) => assignAccount('mailingState', value)}
                    />
                    <Field
                      label="ZIP"
                      value={newAccount.mailingZip}
                      readOnly={false}
                      onChange={(value) => assignAccount('mailingZip', value)}
                    />
                    <Field
                      label="Phone"
                      value={newAccount.phone}
                      readOnly={false}
                      onChange={(value) => assignAccount('phone', value)}
                    />
                    <Field
                      label="Email"
                      value={newAccount.email}
                      readOnly={false}
                      onChange={(value) => assignAccount('email', value)}
                    />
                  </>
                )}
              </div>
            ) : (
              <p className="hint">Stop service leaves this location with no one paying.</p>
            )}

            <Field
              label={dateLabel}
              type="date"
              value={moveDate}
              required
              readOnly={false}
              onChange={(value) => {
                setMoveDate(value)
                setError(null)
              }}
            />
            <label>
              Meter reading
              <input
                inputMode="decimal"
                value={reading}
                required
                autoComplete="off"
                onChange={(event) => {
                  setReading(event.target.value)
                  setError(null)
                }}
              />
              <span className="hint">{readingHint}</span>
            </label>
            {error ? (
              <p className="error" role="alert">
                {error}
              </p>
            ) : null}
            <div className="form-actions">
              <button type="submit" disabled={pending}>
                {pending ? 'Saving…' : action === 'start' ? 'Start service' : action === 'stop' ? 'Stop service' : 'Transfer service'}
              </button>
              {notice ? (
                <p className="saved" role="status">
                  {notice}{' '}
                  <Link to={opsPaths.location(picked.id)}>View location</Link>
                </p>
              ) : null}
            </div>
          </>
        ) : error ? (
          <p className="error" role="alert">
            {error}
          </p>
        ) : null}
      </form>
    </section>
  )
}

function PickList<T extends { id: number }>({
  loading,
  error,
  rows,
  empty,
  render,
}: {
  loading: boolean
  error: string | null
  rows: T[] | null
  empty: string
  render: (row: T) => ReactNode
}) {
  if (error) {
    return (
      <p className="error" role="alert">
        {error}
      </p>
    )
  }
  if (loading || rows === null) {
    return <p className="hint">Loading…</p>
  }
  if (rows.length === 0) {
    return <p className="hint">{empty}</p>
  }
  const shown = rows.slice(0, 20)
  return (
    <div className="pick-list">
      {shown.map((row) => render(row))}
      {rows.length > shown.length ? (
        <p className="hint">Showing {shown.length} of {rows.length}. Keep typing to narrow the list.</p>
      ) : null}
    </div>
  )
}
