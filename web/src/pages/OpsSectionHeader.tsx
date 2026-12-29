import type { ReactNode } from 'react'

export function OpsSectionHeader({
  title,
  subtitle,
  viewOnly,
  roleLabel,
  actions,
}: {
  title: string
  subtitle: string
  viewOnly?: boolean
  roleLabel?: string
  actions?: ReactNode
}) {
  return (
    <div className="ops-section-header">
      <div>
        <h1>{title}</h1>
        <p className="lede">{subtitle}</p>
      </div>
      <div className="ops-section-actions">
        {viewOnly ? <span className="ops-view-tag">View only for {roleLabel}</span> : null}
        {actions}
      </div>
    </div>
  )
}
