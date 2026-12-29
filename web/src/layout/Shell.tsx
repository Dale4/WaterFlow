import { useState, type ReactNode } from 'react'
import { useLocation } from 'react-router'
import { readHost } from '../host.ts'
import { OpsHeader } from './OpsHeader.tsx'
import { OpsSidebar } from './OpsSidebar.tsx'
import { PublicFooter } from './PublicFooter.tsx'
import { PublicHeader } from './PublicHeader.tsx'
import { TopBar } from './TopBar.tsx'

export function Shell({ children }: { children: ReactNode }) {
  const location = useLocation()
  const host = readHost()
  const [opsMenu, setOpsMenu] = useState(false)

  if (location.pathname.startsWith('/ops')) {
    return (
      <div className="ops-shell">
        <OpsHeader onMenu={() => setOpsMenu((current) => !current)} />
        <div className="ops-body">
          <OpsSidebar open={opsMenu} onNavigate={() => setOpsMenu(false)} />
          <div className="ops-main">{children}</div>
        </div>
      </div>
    )
  }

  if (host.kind === 'platform') {
    return (
      <div className="app-shell">
        <TopBar />
        <div className="app-content">{children}</div>
      </div>
    )
  }

  return (
    <div className="public-shell">
      <PublicHeader />
      <div className="public-content">{children}</div>
      <PublicFooter />
    </div>
  )
}
