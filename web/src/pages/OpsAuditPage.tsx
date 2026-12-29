import { OpsSectionHeader } from './OpsSectionHeader.tsx'

export function OpsAuditPage() {
  return (
    <section className="page">
      <OpsSectionHeader
        title="Audit Log"
        subtitle="Who did what and when. Read only for everyone; rows cannot be edited or deleted."
      />
      <div className="stub-panel">The audit log is not available yet. When it is connected, this list will stay read-only.</div>
    </section>
  )
}
