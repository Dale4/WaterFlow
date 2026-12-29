import { useState } from 'react'
import { Link } from 'react-router'
import { formatAddress, listMeters, type MeterListItem } from '../api/directory.ts'
import { useAuth } from '../auth/auth-context.ts'
import { opsPaths } from '../ops/paths.ts'
import { ResultTable } from './ResultTable.tsx'
import { ListResults, SearchPage } from './SearchPage.tsx'
import { useDirectoryList } from './useDirectoryList.ts'

export function MetersPage() {
  const { session, profile } = useAuth()
  const [query, setQuery] = useState('')
  const enabled = Boolean(profile?.tenantId)
  const list = useDirectoryList(session?.token ?? '', query, listMeters, enabled)

  if (!enabled) {
    return (
      <section className="page">
        <h1>Meters</h1>
        <p className="lede">Sign in to a water system to see meters.</p>
      </section>
    )
  }

  return (
    <SearchPage
      title="Meters"
      lede="Search by serial number, make, size, or the location where the meter is installed."
      query={query}
      onQuery={setQuery}
      placeholder="Serial, make, size, or location"
    >
      <ListResults
        loading={list.loading}
        error={list.error}
        rows={list.rows}
        query={list.applied}
        singular="meter"
        plural="meters"
        empty="No meters yet."
        unmatched="No meters match this search."
        render={(rows: MeterListItem[]) => (
          <ResultTable
            columns={['Serial', 'Make', 'Size', 'Status', 'Location']}
            rows={rows.map((row) => ({
              key: String(row.id),
              cells: [
                row.serialNo,
                <>
                  {row.make}
                  {row.model ? <span className="muted"> {row.model}</span> : null}
                </>,
                row.size ?? '—',
                row.status,
                row.serviceLocationId ? (
                  <Link key={`${row.id}-location`} to={opsPaths.location(row.serviceLocationId)}>
                    {row.locationCode}{' '}
                    <span className="muted">
                      {formatAddress(row.streetAddress, row.unit, row.city, row.state, row.zip)}
                    </span>
                  </Link>
                ) : (
                  '—'
                ),
              ],
            }))}
          />
        )}
      />
    </SearchPage>
  )
}
