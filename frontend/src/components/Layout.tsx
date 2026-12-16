import { useEffect, useRef } from 'react'
import { NavLink, Outlet, useLocation, useNavigate } from 'react-router-dom'
import { useAuth } from '../auth'
import { useTheme } from '../theme'

const NAV_ITEMS = [
  { to: '/movimientos', label: 'Movimientos' },
  { to: '/presupuesto', label: 'Presupuesto' },
  { to: '/tarjetas', label: 'Tarjetas' },
  { to: '/deudas', label: 'Deudas' },
  { to: '/ahorro', label: 'Ahorro' },
  { to: '/calendario', label: 'Calendario' },
  { to: '/reportes', label: 'Reportes' },
  { to: '/configuracion', label: 'Configuración' },
]

export function Layout() {
  const { user, logout } = useAuth()
  const { theme, toggleTheme } = useTheme()
  const navigate = useNavigate()
  const location = useLocation()
  const navRef = useRef<HTMLElement>(null)

  useEffect(() => {
    const centerActive = () => {
      const nav = navRef.current
      const active = nav?.querySelector<HTMLElement>('.nav-link.active')
      if (!nav || !active) return
      const left = active.offsetLeft - (nav.clientWidth - active.offsetWidth) / 2
      if (typeof nav.scrollTo === 'function') {
        nav.scrollTo({ left: Math.max(0, left), behavior: 'auto' })
      }
    }
    centerActive()
    window.addEventListener('resize', centerActive)
    return () => window.removeEventListener('resize', centerActive)
  }, [location.pathname])

  async function handleLogout() {
    await logout()
    navigate('/login', { replace: true })
  }

  return (
    <div className="app-shell">
      <header className="topbar">
        <div className="topbar-inner">
          <div className="brand-row">
            <NavLink to="/movimientos" className="brand">
              <span className="brand-mark" aria-hidden="true">
                CF
              </span>
              Control Finanzas Fer
            </NavLink>
            <div className="top-actions">
              {user && <span className="user-email">{user.email}</span>}
              <button
                type="button"
                className="secondary small"
                onClick={toggleTheme}
                aria-label={theme === 'light' ? 'Cambiar a modo noche' : 'Cambiar a modo día'}
              >
                {theme === 'light' ? 'Noche' : 'Día'}
              </button>
              <button type="button" className="secondary small" onClick={() => void handleLogout()}>
                Salir
              </button>
            </div>
          </div>
          <nav className="main-nav" aria-label="Secciones" ref={navRef}>
            {NAV_ITEMS.map((item) => (
              <NavLink
                key={item.to}
                to={item.to}
                className={({ isActive }) => `nav-link${isActive ? ' active' : ''}`}
              >
                {item.label}
              </NavLink>
            ))}
          </nav>
        </div>
      </header>
      <main className="wrap">
        <Outlet />
      </main>
    </div>
  )
}
