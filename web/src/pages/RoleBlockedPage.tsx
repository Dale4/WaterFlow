import { useAuth } from '../auth/auth-context.ts'
import { roleLabel } from '../auth/roles.ts'

export function RoleBlockedPage() {
  const { profile } = useAuth()
  return (
    <section className="page">
      <h1>Not available to your role</h1>
      <p className="lede">
        This console section is not available to the {roleLabel(profile?.role)} role. The sidebar hides sections a role
        cannot open.
      </p>
    </section>
  )
}
