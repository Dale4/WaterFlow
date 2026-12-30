import { useId, useState, type FormEvent } from 'react'
import { Field } from './Field.tsx'
import {
  assessReading,
  formatReadDate,
  formatRegister,
  parseRegister,
  type ReadingBaseline,
} from './reading-check.ts'

export function ReadingForm({
  readDate,
  dateEditable,
  showDateLine,
  onReadDate,
  meterUnit,
  registerDigits,
  baseline,
  pending,
  large,
  onSave,
}: {
  readDate: string
  dateEditable: boolean
  showDateLine?: boolean
  onReadDate?: (value: string) => void
  meterUnit: string | null
  registerDigits: number | null
  baseline: ReadingBaseline
  pending: boolean
  large?: boolean
  onSave: (value: {
    registerValue: number
    readerNote: string
    readType: 'regular' | 'estimated' | 'no_access' | 'meter_broken'
  }) => Promise<void>
}) {
  const registerId = useId()
  const [registerText, setRegisterText] = useState('')
  const [note, setNote] = useState('')
  const [readType, setReadType] = useState<'regular' | 'estimated' | 'no_access' | 'meter_broken'>('regular')
  const [localError, setLocalError] = useState<string | null>(null)
  const parsed = parseRegister(registerText)
  const skipRegister = readType === 'no_access' || readType === 'meter_broken'
  const assessment =
    parsed === null || skipRegister
      ? null
      : assessReading(parsed, baseline.lastRegister, registerDigits, baseline.recentHigh)
  const flagged = (assessment?.warnings.length ?? 0) > 0
  const usageMessage =
    assessment === null
      ? null
      : assessment.warnings.some((warning) => warning.code === 'lower')
        ? 'Lower than last month, check the dial.'
        : assessment.warnings.some((warning) => warning.code === 'high')
          ? 'Far above normal, possible leak or misread.'
          : assessment.usage !== null
            ? 'Within normal range.'
            : null

  async function onSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!skipRegister && parsed === null) {
      setLocalError('Enter a reading of zero or more.')
      return
    }
    setLocalError(null)
    await onSave({
      registerValue: skipRegister ? (baseline.lastRegister ?? 0) : parsed!,
      readerNote: note.trim(),
      readType,
    })
  }

  const lastLabel = baseline.lastKind === 'install' ? 'Install reading' : 'Last reading'
  const unit = meterUnit ? ` ${meterUnit}` : ''

  return (
    <form className={large ? 'reading-entry large' : 'reading-entry'} autoComplete="off" onSubmit={onSubmit}>
      <div className="reading-card">
        <p className="eyebrow">{baseline.lastKind === 'none' ? 'Last reading' : lastLabel}</p>
        <p className="dial">{baseline.lastRegister === null ? 'None yet' : formatRegister(baseline.lastRegister)}</p>
        {baseline.lastReadAt ? <p className="hint">{formatReadDate(baseline.lastReadAt)}</p> : null}
      </div>
      {dateEditable && onReadDate ? (
        <Field label="Date" type="date" value={readDate} required readOnly={false} onChange={onReadDate} />
      ) : showDateLine ? (
        <p className="hint">Reading date {formatReadDate(readDate)}</p>
      ) : null}
      {large ? (
        <div className="choice-group">
          {(
            [
              ['regular', 'Actual'],
              ['no_access', 'No access'],
              ['meter_broken', 'Meter broken'],
              ['estimated', 'Estimated'],
            ] as const
          ).map(([value, label]) => (
            <button
              key={value}
              type="button"
              className={readType === value ? undefined : 'secondary'}
              onClick={() => setReadType(value)}
            >
              {label}
            </button>
          ))}
        </div>
      ) : null}
      <label htmlFor={registerId}>
        New reading
        <input
          id={registerId}
          className="dial-input"
          type="text"
          inputMode="decimal"
          value={registerText}
          required={!skipRegister}
          disabled={pending || skipRegister}
          onChange={(event) => {
            setLocalError(null)
            setRegisterText(event.target.value)
          }}
        />
      </label>
      {assessment && assessment.usage !== null ? (
        <p className="hint">
          {assessment.rollover ? 'Register rolls over. Usage is ' : 'Usage '}
          {formatRegister(assessment.usage)}
          {unit}.
        </p>
      ) : null}
      {usageMessage ? (
        <p className={flagged ? 'warning' : 'hint'} role={flagged ? 'alert' : undefined}>
          {usageMessage}
        </p>
      ) : null}
      {assessment?.warnings.map((warning) => (
        <p className="warning" role="alert" key={warning.code}>
          {warning.message}
        </p>
      ))}
      <label>
        Note
        <input
          type="text"
          value={note}
          disabled={pending}
          onChange={(event) => setNote(event.target.value)}
        />
      </label>
      {localError ? (
        <p className="error" role="alert">
          {localError}
        </p>
      ) : null}
      <button type="submit" disabled={pending}>
        {pending ? 'Saving…' : large ? 'Save & next' : flagged ? 'Save flagged reading' : 'Save reading'}
      </button>
    </form>
  )
}
