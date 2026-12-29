import { useState } from 'react'
import { Link } from 'react-router'
import { formatAddress } from '../api/directory.ts'
import { listReadings, type ReadingHistoryItem } from '../api/readings.ts'
import { useAuth } from '../auth/auth-context.ts'
import { opsPaths } from '../ops/paths.ts'
import { ResultTable } from './ResultTable.tsx'
import { ListResults, SearchPage } from './SearchPage.tsx'
import { formatReadDate, formatRegister } from './reading-check.ts'
import { useDirectoryList } from './useDirectoryList.ts'

export function ReadingsPage() {
  const { session, profile } = useAuth()
  const [query, setQuery] = useState('')
  const enabled = Boolean(profile?.tenantId)
  const list = useDirectoryList(session?.token ?? '', query, listReadings, enabled)

  if (!enabled) {
    return (
      <section className="page">
        <h1>Readings</h1>
        <p className="lede">Sign in to a water system to see readings.</p>
      </section>
    )
  }

  return (
    <SearchPage
      title="Readings"
      lede="The last three months, newest first. Search by location, meter serial, status, or note."
      query={query}
      onQuery={setQuery}
      placeholder="Location, meter, status, or note"
    >
      <ListResults
        loading={list.loading}
        error={list.error}
        rows={list.rows}
        query={list.applied}
        singular="reading"
        plural="readings"
        empty="No readings in the last three months."
        unmatched="No readings match this search."
        render={(rows: ReadingHistoryItem[]) => (
          <ResultTable
            columns={['Date', 'Location', 'Meter', 'Reading', 'Status', 'Note']}
            rows={rows.map((row) => ({
              key: String(row.id),
              cells: [
                formatReadDate(row.readDate),
                <Link key={`${row.id}-location`} to={opsPaths.location(row.serviceLocationId)}>
                  {row.locationCode}{' '}
                  <span className="muted">
                    {formatAddress(row.streetAddress, row.unit, row.city, row.state, row.zip)}
                  </span>
                </Link>,
                row.serialNo,
                <>
                  {formatRegister(row.registerValue)}
                  {row.registerUnit ? <span className="muted"> {row.registerUnit}</span> : null}
                </>,
                row.status === 'suspect' ? <span className="flag">suspect</span> : row.status,
                row.readerNote ?? '—',
              ],
            }))}
          />
        )}
      />
    </SearchPage>
  )
}
