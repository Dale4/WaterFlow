import { BrowserRouter, Route, Routes } from 'react-router'
import { AuthProvider } from './auth/AuthProvider.tsx'
import {
  RequireAuth,
  RequirePlatformAdmin,
  RequirePlatformHost,
  RequireRoute,
  RequireTenantHost,
  RequireWriter,
} from './auth/guards.tsx'
import { readHost } from './host.ts'
import { Shell } from './layout/Shell.tsx'
import { AboutPage } from './pages/AboutPage.tsx'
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
import { MetersPage } from './pages/MetersPage.tsx'
import { TransferPage } from './pages/TransferPage.tsx'
import { LoginPage } from './pages/LoginPage.tsx'
import { ProfilePage } from './pages/ProfilePage.tsx'
import { ReadingsPage } from './pages/ReadingsPage.tsx'
import { RoutePage } from './pages/RoutePage.tsx'
import { ServicesPage } from './pages/ServicesPage.tsx'
import { SettingsPage } from './pages/SettingsPage.tsx'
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
              path="/contact"
              element={
                <RequireTenantHost>
                  <ContactPage />
                </RequireTenantHost>
              }
            />
            <Route path="/login" element={<LoginPage />} />
            <Route
              path="/accounts"
              element={
                <RequireTenantHost>
                  <RequireAuth>
                    <AccountsPage />
                  </RequireAuth>
                </RequireTenantHost>
              }
            />
            <Route
              path="/accounts/:accountId"
              element={
                <RequireTenantHost>
                  <RequireAuth>
                    <AccountPage />
                  </RequireAuth>
                </RequireTenantHost>
              }
            />
            <Route
              path="/locations"
              element={
                <RequireTenantHost>
                  <RequireAuth>
                    <LocationsPage />
                  </RequireAuth>
                </RequireTenantHost>
              }
            />
            <Route
              path="/meters"
              element={
                <RequireTenantHost>
                  <RequireAuth>
                    <MetersPage />
                  </RequireAuth>
                </RequireTenantHost>
              }
            />
            <Route
              path="/readings"
              element={
                <RequireTenantHost>
                  <RequireAuth>
                    <ReadingsPage />
                  </RequireAuth>
                </RequireTenantHost>
              }
            />
            <Route
              path="/locations/new"
              element={
                <RequireTenantHost>
                  <RequireWriter>
                    <LocationCreatePage />
                  </RequireWriter>
                </RequireTenantHost>
              }
            />
            <Route
              path="/locations/:locationId"
              element={
                <RequireTenantHost>
                  <RequireAuth>
                    <LocationPage />
                  </RequireAuth>
                </RequireTenantHost>
              }
            />
            <Route
              path="/route"
              element={
                <RequireTenantHost>
                  <RequireRoute>
                    <RoutePage />
                  </RequireRoute>
                </RequireTenantHost>
              }
            />
            <Route
              path="/transfer"
              element={
                <RequireTenantHost>
                  <RequireWriter>
                    <TransferPage />
                  </RequireWriter>
                </RequireTenantHost>
              }
            />
            <Route
              path="/import"
              element={
                <RequireTenantHost>
                  <RequireWriter>
                    <ImportPage />
                  </RequireWriter>
                </RequireTenantHost>
              }
            />
            <Route
              path="/profile"
              element={
                <RequireAuth>
                  <ProfilePage />
                </RequireAuth>
              }
            />
            <Route
              path="/settings"
              element={
                <RequireAuth>
                  <SettingsPage />
                </RequireAuth>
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
