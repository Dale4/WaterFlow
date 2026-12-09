export function Field({
  label,
  value,
  onChange,
  readOnly,
  required,
  type = 'text',
  wide,
}: {
  label: string
  value: string
  onChange: (value: string) => void
  readOnly: boolean
  required?: boolean
  type?: 'text' | 'date'
  wide?: boolean
}) {
  return (
    <label className={wide ? 'wide' : undefined}>
      {label}
      <input
        type={type}
        value={value}
        required={required}
        disabled={readOnly}
        onChange={(event) => onChange(event.target.value)}
      />
    </label>
  )
}
