import { BrowserRouter, Navigate, Route, Routes, useParams } from 'react-router'
import { AuthProvider } from './auth/AuthProvider.tsx'
import {
  RequireAuth,
  RequireConsole,
  RequireMeterWriter,
  RequirePlatformAdmin,
  RequirePlatformHost,
  RequireSection,
  RequireTenantHost,
  RequireWriter,
} from './auth/guards.tsx'
import { readHost } from './host.ts'
import { Shell } from './layout/Shell.tsx'
import { opsPaths, staffLoginPath } from './ops/paths.ts'
import { AboutPage } from './pages/AboutPage.tsx'
import { AccountCreatePage } from './pages/AccountCreatePage.tsx'
import { AccountPage } from './pages/AccountPage.tsx'
import { AccountsPage } from './pages/AccountsPage.tsx'
import { AdminPage } from './pages/AdminPage.tsx'
import { ContactPage } from './pages/ContactPage.tsx'
import { DocumentsPage } from './pages/DocumentsPage.tsx'
import { HomePage } from './pages/HomePage.tsx'
import { ImportPage } from './pages/ImportPage.tsx'
import { LocationCreatePage } from './pages/LocationCreatePage.tsx'
import { LocationPage } from './pages/LocationPage.tsx'
import { LocationsPage } from './pages/LocationsPage.tsx'
import { LoginPage } from './pages/LoginPage.tsx'
import { MetersPage } from './pages/MetersPage.tsx'
import { OpsAuditPage } from './pages/OpsAuditPage.tsx'
import { OpsBillingPage } from './pages/OpsBillingPage.tsx'
import { OpsDashboardPage } from './pages/OpsDashboardPage.tsx'
import { OpsDocumentsPage } from './pages/OpsDocumentsPage.tsx'
import { OpsGatewaysPage } from './pages/OpsGatewaysPage.tsx'
import { OpsMetersLayout } from './pages/OpsMetersLayout.tsx'
import { ProfilePage } from './pages/ProfilePage.tsx'
import { ReadingsPage } from './pages/ReadingsPage.tsx'
import { RoutePage } from './pages/RoutePage.tsx'
import { ServicesPage } from './pages/ServicesPage.tsx'
import { SettingsPage } from './pages/SettingsPage.tsx'
import { TransferPage } from './pages/TransferPage.tsx'
import { UnknownHostPage } from './pages/UnknownHostPage.tsx'

export default function App() {
  const host = readHost()
  if (host.kind === 'unknown') {
    return <UnknownHostPage />
  }

  return (
    <AuthProvider>
      <BrowserRouter>
        <Shell>
          <Routes>
            <Route path="/" element={<HomePage />} />
            <Route
              path="/about"
              element={
                <RequireTenantHost>
                  <AboutPage />
                </RequireTenantHost>
              }
            />
            <Route
              path="/services"
              element={
                <RequireTenantHost>
                  <ServicesPage />
                </RequireTenantHost>
              }
            />
            <Route
              path="/documents"
              element={
                <RequireTenantHost>
                  <DocumentsPage />
                </RequireTenantHost>
              }
            />
            <Route
              path="/documents/:categorySlug"
              element={
                <RequireTenantHost>
                  <DocumentsPage />
                </RequireTenantHost>
              }
            />
            <Route
              path="/contact"
              element={
                <RequireTenantHost>
                  <ContactPage />
                </RequireTenantHost>
              }
            />
            <Route path="/login" element={host.kind === 'tenant' ? <Navigate to={staffLoginPath} replace /> : <LoginPage />} />
            <Route
              path="/staff/login"
              element={
                <RequireTenantHost>
                  <LoginPage staff />
                </RequireTenantHost>
              }
            />
            <Route
              path="/ops"
              element={
                <RequireTenantHost>
                  <RequireConsole>
                    <RequireSection section="dashboard">
                      <OpsDashboardPage />
                    </RequireSection>
                  </RequireConsole>
                </RequireTenantHost>
              }
            />
            <Route
              path="/ops/meters"
              element={
                <RequireTenantHost>
                  <RequireConsole>
                    <RequireSection section="meters">
                      <OpsMetersLayout />
                    </RequireSection>
                  </RequireConsole>
                </RequireTenantHost>
              }
            >
              <Route index element={<ReadingsPage />} />
              <Route path="directory" element={<MetersPage />} />
              <Route
                path="route"
                element={
                  <RequireMeterWriter>
                    <RoutePage />
                  </RequireMeterWriter>
                }
              />
              <Route
                path="import"
                element={
                  <RequireMeterWriter>
                    <ImportPage />
                  </RequireMeterWriter>
                }
              />
            </Route>
            <Route
              path="/ops/accounts"
              element={
                <RequireTenantHost>
                  <RequireConsole>
                    <RequireSection section="customers">
                      <AccountsPage />
                    </RequireSection>
                  </RequireConsole>
                </RequireTenantHost>
              }
            />
            <Route
              path="/ops/accounts/new"
              element={
                <RequireTenantHost>
                  <RequireConsole>
                    <RequireWriter>
                      <AccountCreatePage />
                    </RequireWriter>
                  </RequireConsole>
                </RequireTenantHost>
              }
            />
            <Route
              path="/ops/accounts/:accountId"
              element={
                <RequireTenantHost>
                  <RequireConsole>
                    <RequireSection section="customers">
                      <AccountPage />
                    </RequireSection>
                  </RequireConsole>
                </RequireTenantHost>
              }
            />
            <Route
              path="/ops/locations"
              element={
                <RequireTenantHost>
                  <RequireConsole>
                    <RequireSection section="customers">
                      <LocationsPage />
                    </RequireSection>
                  </RequireConsole>
                </RequireTenantHost>
              }
            />
            <Route
              path="/ops/locations/new"
              element={
                <RequireTenantHost>
                  <RequireConsole>
                    <RequireWriter>
                      <LocationCreatePage />
                    </RequireWriter>
                  </RequireConsole>
                </RequireTenantHost>
              }
            />
            <Route
              path="/ops/locations/:locationId"
              element={
                <RequireTenantHost>
                  <RequireConsole>
                    <RequireSection section="customers">
                      <LocationPage />
                    </RequireSection>
                  </RequireConsole>
                </RequireTenantHost>
              }
            />
            <Route
              path="/ops/transfer"
              element={
                <RequireTenantHost>
                  <RequireConsole>
                    <RequireWriter>
                      <TransferPage />
                    </RequireWriter>
                  </RequireConsole>
                </RequireTenantHost>
              }
            />
            <Route
              path="/ops/billing"
              element={
                <RequireTenantHost>
                  <RequireConsole>
                    <RequireSection section="billing">
                      <OpsBillingPage />
                    </RequireSection>
                  </RequireConsole>
                </RequireTenantHost>
              }
            />
            <Route
              path="/ops/billing/:tab"
              element={
                <RequireTenantHost>
                  <RequireConsole>
                    <RequireSection section="billing">
                      <OpsBillingPage />
                    </RequireSection>
                  </RequireConsole>
                </RequireTenantHost>
              }
            />
            <Route
              path="/ops/network"
              element={
                <RequireTenantHost>
                  <RequireConsole>
                    <RequireSection section="gateways">
                      <OpsGatewaysPage />
                    </RequireSection>
                  </RequireConsole>
                </RequireTenantHost>
              }
            />
            <Route
              path="/ops/documents"
              element={
                <RequireTenantHost>
                  <RequireConsole>
                    <RequireSection section="documents">
                      <OpsDocumentsPage />
                    </RequireSection>
                  </RequireConsole>
                </RequireTenantHost>
              }
            />
            <Route
              path="/ops/audit"
              element={
                <RequireTenantHost>
                  <RequireConsole>
                    <RequireSection section="audit">
                      <OpsAuditPage />
                    </RequireSection>
                  </RequireConsole>
                </RequireTenantHost>
              }
            />
            <Route
              path="/ops/settings"
              element={
                <RequireTenantHost>
                  <RequireConsole>
                    <RequireSection section="settings">
                      <SettingsPage />
                    </RequireSection>
                  </RequireConsole>
                </RequireTenantHost>
              }
            />
            <Route
              path="/ops/profile"
              element={
                <RequireTenantHost>
                  <RequireConsole>
                    <ProfilePage />
                  </RequireConsole>
                </RequireTenantHost>
              }
            />
            <Route path="/accounts" element={<Navigate to={opsPaths.accounts} replace />} />
            <Route path="/accounts/:accountId" element={<LegacyAccountRedirect />} />
            <Route path="/locations" element={<Navigate to={opsPaths.locations} replace />} />
            <Route path="/locations/new" element={<Navigate to={opsPaths.locationNew} replace />} />
            <Route path="/locations/:locationId" element={<LegacyLocationRedirect />} />
            <Route path="/meters" element={<Navigate to={opsPaths.metersDirectory} replace />} />
            <Route path="/readings" element={<Navigate to={opsPaths.meters} replace />} />
            <Route path="/route" element={<Navigate to={opsPaths.metersRoute} replace />} />
            <Route path="/import" element={<Navigate to={opsPaths.metersImport} replace />} />
            <Route path="/transfer" element={<LegacyTransferRedirect />} />
            <Route
              path="/profile"
              element={
                host.kind === 'tenant' ? (
                  <Navigate to={opsPaths.profile} replace />
                ) : (
                  <RequireAuth>
                    <ProfilePage />
                  </RequireAuth>
                )
              }
            />
            <Route
              path="/settings"
              element={
                host.kind === 'tenant' ? (
                  <Navigate to={opsPaths.settings} replace />
                ) : (
                  <RequireAuth>
                    <SettingsPage />
                  </RequireAuth>
                )
              }
            />
            <Route
              path="/admin"
              element={
                <RequirePlatformHost>
                  <RequirePlatformAdmin>
                    <AdminPage />
                  </RequirePlatformAdmin>
                </RequirePlatformHost>
              }
            />
          </Routes>
        </Shell>
      </BrowserRouter>
    </AuthProvider>
  )
}

function LegacyAccountRedirect() {
  const { accountId } = useParams()
  return <Navigate to={opsPaths.account(accountId ?? '')} replace />
}

function LegacyLocationRedirect() {
  const { locationId } = useParams()
  return <Navigate to={opsPaths.location(locationId ?? '')} replace />
}

function LegacyTransferRedirect() {
  const search = window.location.search
  return <Navigate to={`${opsPaths.transfer}${search}`} replace />
}
