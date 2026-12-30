import { useState, type FormEvent } from 'react'
import { Link, useNavigate } from 'react-router'
import {
  createAccount,
  directoryErrorMessage,
  emptyToNull,
  type AccountInput,
} from '../api/directory.ts'
import { useAuth } from '../auth/auth-context.ts'
import { opsPaths } from '../ops/paths.ts'
import { Field } from './Field.tsx'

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
}

const emptyForm: AccountForm = {
  accountNumber: '',
  name: '',
  accountType: '',
  mailingAddress: '',
  mailingCity: '',
  mailingState: '',
  mailingZip: '',
  phone: '',
  email: '',
  billingPreference: '',
  status: 'Active',
  openedDate: '',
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
    status: form.status.trim() || 'Active',
    openedDate: form.openedDate || null,
    closedDate: null,
  }
}

export function AccountCreatePage() {
  const navigate = useNavigate()
  const { session } = useAuth()
  const token = session?.token ?? ''
  const [form, setForm] = useState(emptyForm)
  const [pending, setPending] = useState(false)
  const [error, setError] = useState<string | null>(null)

  function assign<K extends keyof AccountForm>(key: K, value: AccountForm[K]) {
    setError(null)
    setForm((current) => ({ ...current, [key]: value }))
  }

  async function onSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    setPending(true)
    setError(null)
    try {
      const saved = await createAccount(token, toInput(form))
      navigate(opsPaths.account(saved.id))
    } catch (caught) {
      setError(directoryErrorMessage(caught, 'This account was not saved.'))
    } finally {
      setPending(false)
    }
  }

  return (
    <section className="page">
      <Link className="back" to={opsPaths.accounts}>
        Accounts
      </Link>
      <h1>New account</h1>
      <p className="lede">Add a customer account. Start or transfer service afterward when they should pay for a location.</p>
      <form className="record" autoComplete="off" onSubmit={onSubmit}>
        <Field
          label="Account number"
          value={form.accountNumber}
          required
          readOnly={false}
          onChange={(value) => assign('accountNumber', value)}
        />
        <Field label="Name" value={form.name} required readOnly={false} onChange={(value) => assign('name', value)} />
        <Field
          label="Status"
          value={form.status}
          required
          readOnly={false}
          onChange={(value) => assign('status', value)}
        />
        <Field
          label="Account type"
          value={form.accountType}
          readOnly={false}
          onChange={(value) => assign('accountType', value)}
        />
        <Field
          label="Mailing address"
          value={form.mailingAddress}
          wide
          readOnly={false}
          onChange={(value) => assign('mailingAddress', value)}
        />
        <Field label="City" value={form.mailingCity} readOnly={false} onChange={(value) => assign('mailingCity', value)} />
        <Field
          label="State"
          value={form.mailingState}
          readOnly={false}
          onChange={(value) => assign('mailingState', value)}
        />
        <Field label="ZIP" value={form.mailingZip} readOnly={false} onChange={(value) => assign('mailingZip', value)} />
        <Field label="Phone" value={form.phone} readOnly={false} onChange={(value) => assign('phone', value)} />
        <Field label="Email" value={form.email} readOnly={false} onChange={(value) => assign('email', value)} />
        <Field
          label="Billing preference"
          value={form.billingPreference}
          readOnly={false}
          onChange={(value) => assign('billingPreference', value)}
        />
        <Field
          label="Opened"
          type="date"
          value={form.openedDate}
          readOnly={false}
          onChange={(value) => assign('openedDate', value)}
        />
        {error ? (
          <p className="error wide" role="alert">
            {error}
          </p>
        ) : null}
        <div className="form-actions">
          <button type="submit" disabled={pending}>
            {pending ? 'Saving…' : 'Save account'}
          </button>
        </div>
      </form>
    </section>
  )
}
