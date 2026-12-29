import { NavLink, Outlet, useLocation } from 'react-router'
import { useAuth } from '../auth/auth-context.ts'
import { canWriteMeters, isViewOnly, roleLabel } from '../auth/roles.ts'
import { opsPaths } from '../ops/paths.ts'
import { OpsSectionHeader } from './OpsSectionHeader.tsx'

export function OpsMetersLayout() {
  const { profile } = useAuth()
  const location = useLocation()
  const writer = canWriteMeters(profile?.role)
  const viewOnly = isViewOnly(profile?.role, 'meters')

  return (
    <section className="page">
      <OpsSectionHeader
        title="Meters & Readings"
        subtitle="Readings, route walk, meter directory, and import."
        viewOnly={viewOnly}
        roleLabel={roleLabel(profile?.role)}
        actions={
          writer ? (
            <>
              <NavLink className="button" to={opsPaths.metersImport}>
                Import readings
              </NavLink>
              <NavLink className="button" to={opsPaths.metersRoute}>
                Start route walk
              </NavLink>
            </>
          ) : null
        }
      />
      <div className="ops-tabs">
        <NavLink to={opsPaths.meters} end className={location.pathname === opsPaths.meters ? 'active' : undefined}>
          All readings
        </NavLink>
        <NavLink to={opsPaths.metersDirectory}>Meters</NavLink>
        {writer ? <NavLink to={opsPaths.metersRoute}>Route walk</NavLink> : null}
        {writer ? <NavLink to={opsPaths.metersImport}>Import</NavLink> : null}
      </div>
      <Outlet />
    </section>
  )
}
