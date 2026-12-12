import { BrowserRouter, Route, Routes } from 'react-router'
import { AuthProvider } from './auth/AuthProvider.tsx'
import { RequireAuth, RequirePlatformAdmin, RequireRoute, RequireWriter } from './auth/guards.tsx'
import { Shell } from './layout/Shell.tsx'
import { AccountPage } from './pages/AccountPage.tsx'
import { AccountsPage } from './pages/AccountsPage.tsx'
import { AdminPage } from './pages/AdminPage.tsx'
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
import { SettingsPage } from './pages/SettingsPage.tsx'

export default function App() {
  return (
    <AuthProvider>
      <BrowserRouter>
        <Shell>
          <Routes>
            <Route path="/" element={<HomePage />} />
            <Route path="/login" element={<LoginPage />} />
            <Route
              path="/accounts"
              element={
                <RequireAuth>
                  <AccountsPage />
                </RequireAuth>
              }
            />
            <Route
              path="/accounts/:accountId"
              element={
                <RequireAuth>
                  <AccountPage />
                </RequireAuth>
              }
            />
            <Route
              path="/locations"
              element={
                <RequireAuth>
                  <LocationsPage />
                </RequireAuth>
              }
            />
            <Route
              path="/meters"
              element={
                <RequireAuth>
                  <MetersPage />
                </RequireAuth>
              }
            />
            <Route
              path="/readings"
              element={
                <RequireAuth>
                  <ReadingsPage />
                </RequireAuth>
              }
            />
            <Route
              path="/locations/new"
              element={
                <RequireWriter>
                  <LocationCreatePage />
                </RequireWriter>
              }
            />
            <Route
              path="/locations/:locationId"
              element={
                <RequireAuth>
                  <LocationPage />
                </RequireAuth>
              }
            />
            <Route
              path="/route"
              element={
                <RequireRoute>
                  <RoutePage />
                </RequireRoute>
              }
            />
            <Route
              path="/transfer"
              element={
                <RequireWriter>
                  <TransferPage />
                </RequireWriter>
              }
            />
            <Route
              path="/import"
              element={
                <RequireWriter>
                  <ImportPage />
                </RequireWriter>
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
                <RequirePlatformAdmin>
                  <AdminPage />
                </RequirePlatformAdmin>
              }
            />
          </Routes>
        </Shell>
      </BrowserRouter>
    </AuthProvider>
  )
}
