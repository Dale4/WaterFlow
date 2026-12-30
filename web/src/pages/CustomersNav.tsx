import { NavLink } from 'react-router'
import { useAuth } from '../auth/auth-context.ts'
import { canWriteCustomers, isViewOnly, roleLabel } from '../auth/roles.ts'
import { opsPaths } from '../ops/paths.ts'
import { OpsSectionHeader } from './OpsSectionHeader.tsx'

export function CustomersNav() {
  const { profile } = useAuth()
  return (
    <>
      <OpsSectionHeader
        title="Customers & Accounts"
        subtitle="Accounts, service locations, and who pays at each location."
        viewOnly={isViewOnly(profile?.role, 'customers')}
        roleLabel={roleLabel(profile?.role)}
        actions={
          canWriteCustomers(profile?.role) ? (
            <>
              <NavLink className="button" to={opsPaths.transfer}>
                Transfer service
              </NavLink>
              <NavLink className="button" to={opsPaths.accountNew}>
                New account
              </NavLink>
            </>
          ) : null
        }
      />
      <div className="ops-tabs">
        <NavLink to={opsPaths.accounts}>Accounts</NavLink>
        <NavLink to={opsPaths.locations}>Locations</NavLink>
      </div>
    </>
  )
}
