import { useEffect, useState } from 'react'
import {
  createReading,
  getLocationReadings,
  readingErrorMessage,
  type LocationReadings as LocationReadingsBody,
} from '../api/readings.ts'
import { Field } from './Field.tsx'
import { ReadingForm } from './ReadingForm.tsx'
import { ResultTable } from './ResultTable.tsx'
import { contextForDate, formatReadDate, formatRegister } from './reading-check.ts'

export function LocationReadings({
  locationId,
  token,
  canWrite,
}: {
  locationId: number
  token: string
  canWrite: boolean
}) {
  const [detail, setDetail] = useState<LocationReadingsBody | null>(null)
  const [readDate, setReadDate] = useState('')
  const [loading, setLoading] = useState(true)
  const [pending, setPending] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const [notice, setNotice] = useState<string | null>(null)
  const [version, setVersion] = useState(0)

  useEffect(() => {
    let active = true
    setLoading(true)
    setError(null)
    void (async () => {
      try {
        const next = await getLocationReadings(token, locationId)
        if (!active) {
          return
        }
        setDetail(next)
        setReadDate((current) => (current.length === 0 ? next.today : current))
      } catch (caught) {
        if (!active) {
          return
        }
        setDetail(null)
        setError(readingErrorMessage(caught))
      } finally {
        if (active) {
          setLoading(false)
        }
      }
    })()
    return () => {
      active = false
    }
  }, [token, locationId, version])

  const meter = detail?.meter ?? null
  const baseline =
    meter && readDate
      ? contextForDate(
          detail?.readings ?? [],
          meter.meterId,
          meter.registerDigits,
          { register: meter.installReading, date: meter.installDate },
          readDate,
        )
      : null
  const alreadyEntered = Boolean(detail?.readings.some((reading) => reading.readAt === readDate && reading.meterId === meter?.meterId))

  async function onSave(value: {
    registerValue: number
    readerNote: string
    readType: 'regular' | 'estimated' | 'no_access' | 'meter_broken'
  }) {
    if (!meter || !readDate) {
      return
    }
    setPending(true)
    setError(null)
    setNotice(null)
    try {
      const created = await createReading(token, {
        serviceLocationId: locationId,
        readDate,
        registerValue: value.registerValue,
        readerNote: value.readerNote.length === 0 ? null : value.readerNote,
        source: 'screen',
        readType: value.readType,
      })
      const flagged = created.warnings.map((warning) => warning.message).join(' ')
      setNotice(created.status === 'suspect' ? `Saved as suspect. ${flagged}` : 'Saved.')
      setVersion((current) => current + 1)
    } catch (caught) {
      setError(readingErrorMessage(caught))
    } finally {
      setPending(false)
    }
  }

  return (
    <section className="record-section">
      <h2>Readings</h2>
      {loading ? <p className="hint">Loading readings…</p> : null}
      {error ? (
        <p className="error" role="alert">
          {error}
        </p>
      ) : null}
      {detail && canWrite && meter && baseline ? (
        <>
          <p className="hint">
            Meter {meter.serialNo}. A reading lower than the last one, or much higher than recent use, is saved as
            suspect.
          </p>
          <Field
            label="Date"
            type="date"
            value={readDate}
            required
            readOnly={false}
            onChange={(value) => {
              setNotice(null)
              setError(null)
              setReadDate(value)
            }}
          />
          {alreadyEntered ? null : (
            <ReadingForm
              key={`${locationId}-${readDate}-${version}`}
              readDate={readDate}
              dateEditable={false}
              meterUnit={meter.unit}
              registerDigits={meter.registerDigits}
              baseline={baseline}
              pending={pending}
              onSave={onSave}
            />
          )}
        </>
      ) : null}
      {notice ? <p className="saved">{notice}</p> : null}
      {detail && canWrite && !meter ? (
        <p className="hint">Install a meter here before entering a reading.</p>
      ) : null}
      {detail && canWrite && meter && alreadyEntered ? (
        <p className="hint">This location already has a reading on {formatReadDate(readDate)}.</p>
      ) : null}
      {detail && detail.readings.length === 0 ? <p className="hint">No readings yet.</p> : null}
      {detail && detail.readings.length > 0 ? (
        <ResultTable
          columns={['Date', 'Reading', 'Status', 'Note']}
          rows={detail.readings.map((reading) => ({
            key: String(reading.id),
            cells: [
              formatReadDate(reading.readAt),
              <span key={reading.id}>
                {formatRegister(reading.registerValue)}
                {reading.unit ? <span className="muted"> {reading.unit}</span> : null}
              </span>,
              reading.status === 'suspect' ? <span className="flag">suspect</span> : reading.status,
              reading.readerNote ?? '—',
            ],
          }))}
        />
      ) : null}
    </section>
  )
}
