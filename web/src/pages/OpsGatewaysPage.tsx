import { useEffect, useState } from 'react'
import { formatAddress } from '../api/directory.ts'
import { getNetwork, type NetworkSummary } from '../api/network.ts'
import { useAuth } from '../auth/auth-context.ts'
import { isViewOnly, roleLabel } from '../auth/roles.ts'
import { OpsSectionHeader } from './OpsSectionHeader.tsx'
import { ResultTable } from './ResultTable.tsx'

export function OpsGatewaysPage() {
  const { session, profile } = useAuth()
  const token = session?.token ?? ''
  const [summary, setSummary] = useState<NetworkSummary | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [loading, setLoading] = useState(true)

  useEffect(() => {
    if (!token) {
      return
    }
    let active = true
    setLoading(true)
    void (async () => {
      try {
        const next = await getNetwork(token)
        if (active) {
          setSummary(next)
          setError(null)
        }
      } catch {
        if (active) {
          setSummary(null)
          setError('Gateway and radio status could not be loaded.')
        }
      } finally {
        if (active) {
          setLoading(false)
        }
      }
    })()
    return () => {
      active = false
    }
  }, [token])

  return (
    <section className="page">
      <OpsSectionHeader
        title="Gateways & Network"
        subtitle="LoRaWAN gateways, backhaul, and meter radios."
        viewOnly={isViewOnly(profile?.role, 'gateways')}
        roleLabel={roleLabel(profile?.role)}
      />
      {error ? (
        <p className="error" role="alert">
          {error}
        </p>
      ) : null}
      {loading ? <p className="hint">Loading…</p> : null}
      {summary ? (
        <>
          <div className="tiles">
            <div className="tile">
              <p className="hint">Gateways online</p>
              <strong>—</strong>
              <p className="hint">Gateway status is not stored yet.</p>
            </div>
            <div className="tile">
              <p className="hint">Radios joined</p>
              <strong>
                {summary.radiosJoined} / {summary.radiosRegistered}
              </strong>
              <p className="hint">of registered radios</p>
            </div>
            <div className="tile">
              <p className="hint">Uplinks, last 24 h</p>
              <strong>—</strong>
              <p className="hint">Uplink history is not stored yet.</p>
            </div>
          </div>
          <div className="panel">
            <div className="panel-head">
              <h2>Gateways</h2>
            </div>
            <p className="hint">Gateway records are not stored yet.</p>
          </div>
          <div className="panel">
            <div className="panel-head">
              <h2>Meter radios</h2>
            </div>
            {summary.radios.length === 0 ? <p className="hint">No radios are registered for this water company.</p> : null}
            {summary.radios.length > 0 ? (
              <ResultTable
                columns={['Location', 'DevEUI', 'Status', 'Meter', 'Last uplink', 'Signal (SNR)', 'Likely cause']}
                rows={summary.radios.map((radio) => ({
                  key: String(radio.id),
                  cells: [
                    radio.locationCode
                      ? `${radio.locationCode} ${formatAddress(radio.streetAddress, radio.unit, radio.city, radio.state, radio.zip)}`
                      : '—',
                    radio.devEui,
                    radio.status || '—',
                    radio.serialNo ?? '—',
                    '—',
                    '—',
                    radio.likelyCause ?? '—',
                  ],
                }))}
              />
            ) : null}
          </div>
          <p className="hint">Radio keys are never shown or stored in WaterFlow.</p>
        </>
      ) : null}
    </section>
  )
}
