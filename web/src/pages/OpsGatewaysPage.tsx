import { useAuth } from '../auth/auth-context.ts'
import { isViewOnly, roleLabel } from '../auth/roles.ts'
import { OpsSectionHeader } from './OpsSectionHeader.tsx'

export function OpsGatewaysPage() {
  const { profile } = useAuth()
  return (
    <section className="page">
      <OpsSectionHeader
        title="Gateways & Network"
        subtitle="LoRaWAN gateways, backhaul, and meter radios."
        viewOnly={isViewOnly(profile?.role, 'gateways')}
        roleLabel={roleLabel(profile?.role)}
      />
      <div className="stub-panel">
        Gateway and radio status is not available yet. Radio keys are never shown or stored in WaterFlow.
      </div>
    </section>
  )
}
