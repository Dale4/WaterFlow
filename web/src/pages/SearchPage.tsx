import type { ReactNode } from 'react'

export function SearchPage({
  title,
  lede,
  query,
  onQuery,
  placeholder = 'Number, name, or address',
  aside,
  children,
}: {
  title: string
  lede: string
  query: string
  onQuery: (value: string) => void
  placeholder?: string
  aside?: ReactNode
  children: ReactNode
}) {
  return (
    <section className="page">
      <h1>{title}</h1>
      <p className="lede">{lede}</p>
      <div className="toolbar">
        <label className="search">
          Search
          <input
            type="search"
            value={query}
            placeholder={placeholder}
            autoComplete="off"
            onChange={(event) => onQuery(event.target.value)}
          />
        </label>
        {aside}
      </div>
      {children}
    </section>
  )
}

export function ListResults<T>({
  loading,
  error,
  rows,
  query,
  singular,
  plural,
  empty,
  unmatched,
  render,
}: {
  loading: boolean
  error: string | null
  rows: T[] | null
  query: string
  singular: string
  plural: string
  empty: string
  unmatched: string
  render: (rows: T[]) => ReactNode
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
    return <p className="hint">{query ? unmatched : empty}</p>
  }

  const count = query
    ? rows.length === 1
      ? `1 ${singular} matches.`
      : `${rows.length} ${plural} match.`
    : rows.length === 1
      ? `1 ${singular}.`
      : `${rows.length} ${plural}.`

  return (
    <>
      <p className="hint count">{count}</p>
      {render(rows)}
    </>
  )
}
