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
  onSave: (value: { registerValue: number; readerNote: string }) => Promise<void>
}) {
  const registerId = useId()
  const [registerText, setRegisterText] = useState('')
  const [note, setNote] = useState('')
  const [localError, setLocalError] = useState<string | null>(null)
  const parsed = parseRegister(registerText)
  const assessment =
    parsed === null
      ? null
      : assessReading(parsed, baseline.lastRegister, registerDigits, baseline.recentHigh)
  const flagged = (assessment?.warnings.length ?? 0) > 0

  async function onSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (parsed === null) {
      setLocalError('Enter a reading of zero or more.')
      return
    }
    setLocalError(null)
    await onSave({ registerValue: parsed, readerNote: note.trim() })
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
      <label htmlFor={registerId}>
        New reading
        <input
          id={registerId}
          className="dial-input"
          type="text"
          inputMode="decimal"
          value={registerText}
          required
          disabled={pending}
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
        {pending ? 'Saving…' : flagged ? 'Save flagged reading' : 'Save reading'}
      </button>
    </form>
  )
}
