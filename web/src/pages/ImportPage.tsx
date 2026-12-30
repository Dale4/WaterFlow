import { useEffect, useState, type ChangeEvent } from 'react'
import {
  commitImport,
  getImportStatus,
  importErrorMessage,
  ImportRejectedError,
  previewImport,
  previewSummary,
  type ImportKind,
  type ImportResult,
  type ImportStatus,
} from '../api/imports.ts'
import { useAuth } from '../auth/auth-context.ts'

const maxBytes = 5 * 1024 * 1024

const stepCopy: Record<
  ImportKind,
  { title: string; description: string; save: string; singular: string; plural: string }
> = {
  accounts: {
    title: 'Accounts',
    description:
      'Customer accounts. AccountNumber, Name, and Status are required. Dates use YYYY-MM-DD.',
    save: 'Save accounts',
    singular: 'account',
    plural: 'accounts',
  },
  'service-locations': {
    title: 'Service locations',
    description: 'Places where service is delivered. LocationNumber, LocationType, and Status are required.',
    save: 'Save service locations',
    singular: 'service location',
    plural: 'service locations',
  },
  meters: {
    title: 'Meters',
    description:
      'Meters from the route sheet or the vendor shipping list. SerialNo and Make identify the meter. An installed row looks up LocationNumber and records the installation at midnight Pacific time. Any other status, including in stock, saves the meter and leaves the installation blank. Dates use YYYY-MM-DD or M/D/YYYY.',
    save: 'Save meters',
    singular: 'meter',
    plural: 'meters',
  },
  'account-services': {
    title: 'Account services',
    description:
      'Links an account to a service location. LocationNumber, AccountNumber, and StartDate are required. A row whose account or location is missing is listed by its row number.',
    save: 'Save account services',
    singular: 'account service',
    plural: 'account services',
  },
  readings: {
    title: 'Readings',
    description:
      'Old meter readings. LocationNumber, ReadDate, and RegisterValue are required. The date looks up the meter installed at that location. A reading from before that install date is stored on the earliest meter there. Dates use YYYY-MM-DD or M/D/YYYY. A row already marked suspect is saved that way.',
    save: 'Save readings',
    singular: 'reading',
    plural: 'readings',
  },
}

function savedText(kind: ImportKind, count: number) {
  const copy = stepCopy[kind]
  const noun = count === 1 ? copy.singular : copy.plural
  return `Saved ${count} ${noun}.`
}

function loadedText(count: number | null, failed: boolean, singular: string, plural: string) {
  if (count === null) {
    return failed ? 'Loaded count is unavailable.' : 'Checking what is already loaded…'
  }
  return `${count} ${count === 1 ? singular : plural} loaded`
}

function meterLock(status: ImportStatus | null, failed: boolean) {
  if (failed) {
    return 'This step opens once service locations have loaded.'
  }
  if (!status) {
    return 'Checking service locations…'
  }
  if (status.serviceLocationCount > 0) {
    return null
  }
  return 'Load service locations first. An installed meter looks up a location number.'
}

function readingLock(status: ImportStatus | null, failed: boolean) {
  if (failed) {
    return 'This step opens once meters have loaded.'
  }
  if (!status) {
    return 'Checking meters…'
  }
  if (status.meterCount > 0) {
    return null
  }
  return 'Load meters first. A reading is stored on the meter at that location.'
}

function accountServiceLock(status: ImportStatus | null, failed: boolean) {
  if (failed) {
    return 'This step opens once accounts and service locations have both loaded.'
  }
  if (!status) {
    return 'Checking accounts and service locations…'
  }
  if (status.accountCount > 0 && status.serviceLocationCount > 0) {
    return null
  }
  if (status.accountCount > 0) {
    return 'Service locations still need to load. This step opens after that.'
  }
  if (status.serviceLocationCount > 0) {
    return 'Accounts still need to load. This step opens after that.'
  }
  return 'Load accounts and service locations first. This step opens after both have loaded.'
}

export function ImportPage() {
  const { session } = useAuth()
  const token = session?.token ?? ''
  const [status, setStatus] = useState<ImportStatus | null>(null)
  const [statusError, setStatusError] = useState<string | null>(null)
  const [version, setVersion] = useState(0)

  useEffect(() => {
    let active = true
    void (async () => {
      try {
        const next = await getImportStatus(token)
        if (!active) {
          return
        }
        setStatus(next)
        setStatusError(null)
      } catch (caught) {
        if (!active) {
          return
        }
        setStatusError(importErrorMessage(caught))
      }
    })()
    return () => {
      active = false
    }
  }, [token, version])

  const servicesReady = (status?.accountCount ?? 0) > 0 && (status?.serviceLocationCount ?? 0) > 0

  return (
    <section className="page">
      <h1>Import data</h1>
      <p className="lede">
        Load accounts and service locations in either order. Meters come after service locations, because an installed
        meter looks up a location. Account services come after both accounts and service locations. Readings come after
        meters, because a reading is stored on the meter at that location. Each file is checked before it is saved.
        Rows that already match stay unchanged. New rows are saved. When a row conflicts or has an error, the whole file
        stays out so you can fix it and upload it again.
      </p>
      {statusError ? (
        <p className="error" role="alert">
          {statusError}
        </p>
      ) : null}
      <ol className="import-steps">
        <ImportStep
          kind="accounts"
          token={token}
          enabled
          loaded={loadedText(status ? status.accountCount : null, statusError !== null, 'account', 'accounts')}
          onSaved={() => setVersion((current) => current + 1)}
        />
        <ImportStep
          kind="service-locations"
          token={token}
          enabled
          loaded={loadedText(
            status ? status.serviceLocationCount : null,
            statusError !== null,
            'service location',
            'service locations',
          )}
          onSaved={() => setVersion((current) => current + 1)}
        />
        <ImportStep
          kind="meters"
          token={token}
          enabled={(status?.serviceLocationCount ?? 0) > 0}
          lockReason={meterLock(status, statusError !== null)}
          loaded={loadedText(status ? status.meterCount : null, statusError !== null, 'meter', 'meters')}
          onSaved={() => setVersion((current) => current + 1)}
        />
        <ImportStep
          kind="account-services"
          token={token}
          enabled={servicesReady}
          lockReason={accountServiceLock(status, statusError !== null)}
          loaded={loadedText(
            status ? status.accountServiceCount : null,
            statusError !== null,
            'account service',
            'account services',
          )}
          onSaved={() => setVersion((current) => current + 1)}
        />
        <ImportStep
          kind="readings"
          token={token}
          enabled={(status?.meterCount ?? 0) > 0}
          lockReason={readingLock(status, statusError !== null)}
          loaded={loadedText(status ? status.readingCount : null, statusError !== null, 'reading', 'readings')}
          onSaved={() => setVersion((current) => current + 1)}
        />
      </ol>
    </section>
  )
}

function ImportStep({
  kind,
  token,
  enabled,
  lockReason,
  loaded,
  onSaved,
}: {
  kind: ImportKind
  token: string
  enabled: boolean
  lockReason?: string | null
  loaded: string
  onSaved: () => void
}) {
  const copy = stepCopy[kind]
  const [file, setFile] = useState<File | null>(null)
  const [inputKey, setInputKey] = useState(0)
  const [preview, setPreview] = useState<ImportResult | null>(null)
  const [notice, setNotice] = useState<string | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [pending, setPending] = useState<'preview' | 'save' | null>(null)

  const canSave = Boolean(
    preview && preview.errorRows === 0 && preview.conflictRows === 0 && preview.newRows > 0 && preview.savedRows === 0,
  )

  function onFileChange(event: ChangeEvent<HTMLInputElement>) {
    setFile(event.target.files?.[0] ?? null)
    setPreview(null)
    setNotice(null)
    setError(null)
  }

  async function run(action: 'preview' | 'save') {
    if (!file || !enabled) {
      return
    }
    if (file.size === 0) {
      setError('Choose a CSV file.')
      return
    }
    if (file.size > maxBytes) {
      setError('That file is larger than 5 MB.')
      return
    }

    setPending(action)
    setError(null)
    try {
      const result =
        action === 'preview' ? await previewImport(kind, file, token) : await commitImport(kind, file, token)
      if (result.savedRows > 0) {
        setPreview(null)
        setFile(null)
        setInputKey((current) => current + 1)
        setNotice(savedText(kind, result.savedRows))
        onSaved()
        return
      }
      setNotice(null)
      setPreview(result)
    } catch (caught) {
      if (caught instanceof ImportRejectedError) {
        setNotice(null)
        setPreview(caught.result)
        return
      }
      setError(importErrorMessage(caught))
    } finally {
      setPending(null)
    }
  }

  return (
    <li className={enabled ? 'import-step' : 'import-step locked'}>
      <h2>{copy.title}</h2>
      <p className="hint">{copy.description}</p>
      <p className="hint">{loaded}</p>
      {lockReason ? <p className="hint">{lockReason}</p> : null}
      <form
        onSubmit={(event) => {
          event.preventDefault()
        }}
      >
        <fieldset disabled={!enabled}>
          <label>
            CSV file
            <input
              key={inputKey}
              type="file"
              accept=".csv,text/csv"
              disabled={!enabled || pending !== null}
              onClick={(event) => {
                event.currentTarget.value = ''
              }}
              onChange={onFileChange}
            />
          </label>
          {file ? <p className="hint">Selected file: {file.name}</p> : null}
          <div className="import-actions">
            <button
              type="button"
              className={pending === 'preview' ? 'secondary busy' : 'secondary'}
              disabled={!enabled || !file || pending !== null}
              onClick={() => void run('preview')}
            >
              {pending === 'preview' ? 'Checking…' : 'Preview'}
            </button>
            <button
              type="button"
              className={pending === 'save' ? 'busy' : undefined}
              disabled={!enabled || !canSave || pending !== null}
              onClick={() => void run('save')}
            >
              {pending === 'save' ? 'Saving…' : copy.save}
            </button>
          </div>
        </fieldset>
      </form>
      {error ? (
        <p className="error" role="alert">
          {error}
        </p>
      ) : null}
      {preview ? (
        <div className="preview">
          <p className="preview-summary" aria-live="polite">
            {previewSummary(preview)}{' '}
            {preview.errorRows > 0 || preview.conflictRows > 0 ? (
              <span className="error">Nothing was saved. Fix the file and upload it again.</span>
            ) : preview.newRows === 0 ? (
              <span className="hint">Every row already matches. Nothing new to save.</span>
            ) : (
              <span className="hint">Nothing has been saved yet. Save adds only the new rows.</span>
            )}
          </p>
          <ul className="preview-groups">
            <li>{preview.newRows === 1 ? '1 new row' : `${preview.newRows} new rows`}</li>
            <li>{preview.matchedRows === 1 ? '1 matched row' : `${preview.matchedRows} matched rows`}</li>
            <li>{preview.conflictRows === 1 ? '1 conflict' : `${preview.conflictRows} conflicts`}</li>
          </ul>
          {preview.errors.length > 0 ? (
            <div className="table-wrap preview-table">
              <table>
                <caption className="hint">Row numbers match the line numbers in the file.</caption>
                <thead>
                  <tr>
                    <th scope="col">Row</th>
                    <th scope="col">Why</th>
                  </tr>
                </thead>
                <tbody>
                  {preview.errors.map((item) => (
                    <tr key={`${item.row}-${item.message}`}>
                      <td>{item.row}</td>
                      <td>{item.message}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          ) : null}
        </div>
      ) : null}
      {notice ? <p className="saved">{notice}</p> : null}
    </li>
  )
}
