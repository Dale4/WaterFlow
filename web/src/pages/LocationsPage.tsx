import { useState } from 'react'
import { Link } from 'react-router'
import { formatAddress, listServiceLocations, type ServiceLocationListItem } from '../api/directory.ts'
import { useAuth } from '../auth/auth-context.ts'
import { canWriteCustomers } from '../auth/roles.ts'
import { opsPaths } from '../ops/paths.ts'
import { CustomersNav } from './CustomersNav.tsx'
import { ResultTable } from './ResultTable.tsx'
import { ListResults, SearchPage } from './SearchPage.tsx'
import { useDirectoryList } from './useDirectoryList.ts'

export function LocationsPage() {
  const { session, profile } = useAuth()
  const [query, setQuery] = useState('')
  const enabled = Boolean(profile?.tenantId)
  const list = useDirectoryList(session?.token ?? '', query, listServiceLocations, enabled)

  if (!enabled) {
    return (
      <section className="page">
        <h1>Service locations</h1>
        <p className="lede">Sign in to a water system to see service locations.</p>
      </section>
    )
  }

  return (
    <>
      <CustomersNav />
    <SearchPage
      title="Service locations"
      lede="Search by location number, street address, or the account that pays for it now."
      query={query}
      onQuery={setQuery}
      aside={
        canWriteCustomers(profile?.role) ? (
          <Link className="button" to={opsPaths.locationNew}>
            New location
          </Link>
        ) : null
      }
    >
      <ListResults
        loading={list.loading}
        error={list.error}
        rows={list.rows}
        query={list.applied}
        singular="location"
        plural="locations"
        empty="No service locations yet."
        unmatched="No service locations match this search."
        render={(rows: ServiceLocationListItem[]) => (
          <ResultTable
            columns={['Number', 'Address', 'Pays now', 'Status']}
            rows={rows.map((row) => ({
              key: String(row.id),
              cells: [
                <Link key={`${row.id}-number`} to={opsPaths.location(row.id)}>
                  {row.locationCode}
                </Link>,
                formatAddress(row.streetAddress, row.unit, row.city, row.state, row.zip),
                row.accountId ? (
                  <Link key={`${row.id}-payer`} to={opsPaths.account(row.accountId)}>
                    {row.accountName} <span className="muted">{row.accountNumber}</span>
                  </Link>
                ) : (
                  '—'
                ),
                row.status,
              ],
            }))}
          />
        )}
      />
    </SearchPage>
    </>
  )
}
