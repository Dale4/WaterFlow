import { useState, type FormEvent } from 'react'
import { Link, useNavigate } from 'react-router'
import {
  createServiceLocation,
  directoryErrorMessage,
  emptyToNull,
  type ServiceLocationInput,
} from '../api/directory.ts'
import { useAuth } from '../auth/auth-context.ts'
import { opsPaths } from '../ops/paths.ts'
import { Field } from './Field.tsx'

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

const emptyForm: LocationForm = {
  locationCode: '',
  locationType: '',
  status: 'Active',
  streetAddress: '',
  unit: '',
  city: '',
  state: '',
  zip: '',
  apn: '',
  route: '',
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

export function LocationCreatePage() {
  const navigate = useNavigate()
  const { session } = useAuth()
  const token = session?.token ?? ''
  const [form, setForm] = useState(emptyForm)
  const [pending, setPending] = useState(false)
  const [error, setError] = useState<string | null>(null)

  function assign<K extends keyof LocationForm>(key: K, value: LocationForm[K]) {
    setError(null)
    setForm((current) => ({ ...current, [key]: value }))
  }

  async function onSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    setPending(true)
    setError(null)
    try {
      const saved = await createServiceLocation(token, toInput(form))
      navigate(opsPaths.location(saved.id))
    } catch (caught) {
      setError(directoryErrorMessage(caught, 'This service location was not saved.'))
    } finally {
      setPending(false)
    }
  }

  return (
    <section className="page">
      <Link className="back" to={opsPaths.locations}>
        Service locations
      </Link>
      <h1>New service location</h1>
      <p className="lede">
        Add a house connection or other place where water is delivered. Start service afterward when someone should pay
        for it.
      </p>
      <form className="record" autoComplete="off" onSubmit={onSubmit}>
        <Field
          label="Location number"
          value={form.locationCode}
          required
          readOnly={false}
          onChange={(value) => assign('locationCode', value)}
        />
        <Field
          label="Location type"
          value={form.locationType}
          required
          readOnly={false}
          onChange={(value) => assign('locationType', value)}
        />
        <Field
          label="Status"
          value={form.status}
          required
          readOnly={false}
          onChange={(value) => assign('status', value)}
        />
        <Field label="Route" value={form.route} readOnly={false} onChange={(value) => assign('route', value)} />
        <Field
          label="Street address"
          value={form.streetAddress}
          readOnly={false}
          onChange={(value) => assign('streetAddress', value)}
        />
        <Field label="Unit" value={form.unit} readOnly={false} onChange={(value) => assign('unit', value)} />
        <Field label="City" value={form.city} readOnly={false} onChange={(value) => assign('city', value)} />
        <Field label="State" value={form.state} readOnly={false} onChange={(value) => assign('state', value)} />
        <Field label="ZIP" value={form.zip} readOnly={false} onChange={(value) => assign('zip', value)} />
        <Field label="APN" value={form.apn} readOnly={false} onChange={(value) => assign('apn', value)} />
        {error ? (
          <p className="error wide" role="alert">
            {error}
          </p>
        ) : null}
        <div className="form-actions">
          <button type="submit" disabled={pending}>
            {pending ? 'Saving…' : 'Save location'}
          </button>
        </div>
      </form>
    </section>
  )
}
