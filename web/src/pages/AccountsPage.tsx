import { useCallback, useState } from 'react'
import { Link } from 'react-router'
import {
  formatAddress,
  listAccounts,
  type AccountListItem,
  type AccountListLocation,
} from '../api/directory.ts'
import { useAuth } from '../auth/auth-context.ts'
import { opsPaths } from '../ops/paths.ts'
import { CustomersNav } from './CustomersNav.tsx'
import { ResultTable } from './ResultTable.tsx'
import { ListResults, SearchPage } from './SearchPage.tsx'
import { useDirectoryList } from './useDirectoryList.ts'

function locationText(locations: AccountListLocation[]) {
  if (locations.length === 0) {
    return '—'
  }
  return locations
    .map((location) =>
      `${location.locationCode} ${formatAddress(location.streetAddress, location.unit, location.city, location.state, location.zip)}`.trim(),
    )
    .join('; ')
}

function typeText(locations: AccountListLocation[]) {
  const types = [...new Set(locations.map((location) => location.locationType).filter((value) => value.length > 0))]
  return types.length > 0 ? types.join(', ') : '—'
}

function meterText(locations: AccountListLocation[]) {
  const meters = locations.map((location) => location.meterSerial).filter((value): value is string => Boolean(value))
  return meters.length > 0 ? meters.join(', ') : '—'
}

function statusClass(status: string) {
  return status.toLowerCase() === 'closed' ? 'tag closed' : 'tag good'
}

export function AccountsPage() {
  const { session, profile } = useAuth()
  const [query, setQuery] = useState('')
  const [status, setStatus] = useState('all')
  const enabled = Boolean(profile?.tenantId)
  const load = useCallback(
    (token: string, nextQuery: string) => listAccounts(token, nextQuery, status),
    [status],
  )
  const list = useDirectoryList(session?.token ?? '', query, load, enabled)

  if (!enabled) {
    return (
      <section className="page">
        <h1>Accounts</h1>
        <p className="lede">Sign in to a water system to see accounts.</p>
      </section>
    )
  }

  return (
    <>
      <CustomersNav />
      <SearchPage
        title="Accounts"
        lede="Search by name, account number, or address."
        query={query}
        onQuery={setQuery}
        placeholder="Name, account number, address"
        aside={
          <label className="search">
            Status
            <select value={status} onChange={(event) => setStatus(event.target.value)} aria-label="Account status">
              <option value="all">All statuses</option>
              <option value="Active">Active</option>
              <option value="Closed">Closed</option>
            </select>
          </label>
        }
      >
        <ListResults
          loading={list.loading}
          error={list.error}
          rows={list.rows}
          query={list.applied || (status !== 'all' ? status : '')}
          singular="account"
          plural="accounts"
          empty="No accounts yet."
          unmatched="No accounts match this search."
          render={(rows: AccountListItem[]) => (
            <ResultTable
              columns={['Account', 'Name', 'Service location', 'Type', 'Meter', 'Status']}
              rows={rows.map((row) => ({
                key: String(row.id),
                cells: [
                  <Link key={`${row.id}-number`} to={opsPaths.account(row.id)}>
                    {row.accountNumber}
                  </Link>,
                  <Link key={`${row.id}-name`} to={opsPaths.account(row.id)}>
                    {row.name}
                  </Link>,
                  locationText(row.currentLocations ?? []),
                  typeText(row.currentLocations ?? []),
                  meterText(row.currentLocations ?? []),
                  <span key={`${row.id}-status`} className={statusClass(row.status)}>
                    {row.status}
                  </span>,
                ],
              }))}
            />
          )}
        />
      </SearchPage>
    </>
  )
}
