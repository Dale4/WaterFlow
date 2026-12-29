import { useState } from 'react'
import { Link } from 'react-router'
import { formatAddress, listAccounts, type AccountListItem } from '../api/directory.ts'
import { useAuth } from '../auth/auth-context.ts'
import { opsPaths } from '../ops/paths.ts'
import { CustomersNav } from './CustomersNav.tsx'
import { ResultTable } from './ResultTable.tsx'
import { ListResults, SearchPage } from './SearchPage.tsx'
import { useDirectoryList } from './useDirectoryList.ts'

export function AccountsPage() {
  const { session, profile } = useAuth()
  const [query, setQuery] = useState('')
  const enabled = Boolean(profile?.tenantId)
  const list = useDirectoryList(session?.token ?? '', query, listAccounts, enabled)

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
      lede="Search by account number, name, or mailing address."
      query={query}
      onQuery={setQuery}
    >
      <ListResults
        loading={list.loading}
        error={list.error}
        rows={list.rows}
        query={list.applied}
        singular="account"
        plural="accounts"
        empty="No accounts yet."
        unmatched="No accounts match this search."
        render={(rows: AccountListItem[]) => (
          <ResultTable
            columns={['Number', 'Name', 'Address', 'Status']}
            rows={rows.map((row) => ({
              key: String(row.id),
              cells: [
                <Link key={`${row.id}-number`} to={opsPaths.account(row.id)}>
                  {row.accountNumber}
                </Link>,
                <Link key={`${row.id}-name`} to={opsPaths.account(row.id)}>
                  {row.name}
                </Link>,
                formatAddress(row.mailingAddress, null, row.mailingCity, row.mailingState, row.mailingZip),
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
