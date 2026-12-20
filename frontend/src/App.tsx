import { BrowserRouter, Navigate, Outlet, Route, Routes } from 'react-router-dom'
import { AuthProvider, useAuth } from './auth'
import { Layout } from './components/Layout'
import { OfflineScreen } from './components/OfflineScreen'
import { ToastProvider } from './components/Toast'
import { Budgets } from './pages/Budgets'
import { Calendar } from './pages/Calendar'
import { Cards } from './pages/Cards'
import { Debts } from './pages/Debts'
import { Login } from './pages/Login'
import { Movements } from './pages/Movements'
import { Purchases } from './pages/Purchases'
import { Reports } from './pages/Reports'
import { Savings } from './pages/Savings'
import { Settings } from './pages/Settings'

function RequireAuth() {
  const { status, retry } = useAuth()
  if (status === 'loading') {
    return <div className="auth-loading">Cargando…</div>
  }
  if (status === 'offline') {
    return <OfflineScreen onRetry={retry} />
  }
  if (status === 'anonymous') {
    return <Navigate to="/login" replace />
  }
  return <Outlet />
}

export default function App() {
  return (
    <BrowserRouter>
      <ToastProvider>
        <AuthProvider>
          <Routes>
            <Route path="/login" element={<Login />} />
            <Route element={<RequireAuth />}>
              <Route element={<Layout />}>
                <Route index element={<Navigate to="/movimientos" replace />} />
                <Route path="/movimientos" element={<Movements />} />
                <Route path="/presupuesto" element={<Budgets />} />
                <Route path="/tarjetas" element={<Cards />} />
                <Route path="/compras" element={<Purchases />} />
                <Route path="/deudas" element={<Debts />} />
                <Route path="/ahorro" element={<Savings />} />
                <Route path="/calendario" element={<Calendar />} />
                <Route path="/reportes" element={<Reports />} />
                <Route path="/configuracion" element={<Settings />} />
              </Route>
            </Route>
            <Route path="*" element={<Navigate to="/movimientos" replace />} />
          </Routes>
        </AuthProvider>
      </ToastProvider>
    </BrowserRouter>
  )
}
