import { useEffect, useRef, useState } from 'react'
import { NavLink, Outlet, useLocation, useNavigate } from 'react-router-dom'
import { useAuth } from '../auth'
import { useOnlineStatus } from '../lib/useOnlineStatus'
import { useTheme } from '../theme'

const NAV_ITEMS = [
  { to: '/movimientos', label: 'Movimientos' },
  { to: '/presupuesto', label: 'Presupuesto' },
  { to: '/tarjetas', label: 'Tarjetas' },
  { to: '/compras', label: 'Compras' },
  { to: '/deudas', label: 'Deudas' },
  { to: '/ahorro', label: 'Ahorro' },
  { to: '/calendario', label: 'Calendario' },
  { to: '/reportes', label: 'Reportes' },
  { to: '/configuracion', label: 'Configuración' },
]

type NavIconName =
  | 'movimientos'
  | 'tarjetas'
  | 'compras'
  | 'deudas'
  | 'calendario'
  | 'presupuesto'
  | 'ahorro'
  | 'reportes'
  | 'configuracion'
  | 'more'

const MOBILE_PRIMARY: { to: string; label: string; icon: NavIconName }[] = [
  { to: '/movimientos', label: 'Movimientos', icon: 'movimientos' },
  { to: '/tarjetas', label: 'Tarjetas', icon: 'tarjetas' },
  { to: '/deudas', label: 'Deudas', icon: 'deudas' },
  { to: '/calendario', label: 'Calendario', icon: 'calendario' },
]

const MORE_GROUPS: { title: string; items: { to: string; label: string; icon: NavIconName }[] }[] = [
  {
    title: 'Planificación',
    items: [
      { to: '/compras', label: 'Compras', icon: 'compras' },
      { to: '/presupuesto', label: 'Presupuesto', icon: 'presupuesto' },
      { to: '/ahorro', label: 'Ahorro', icon: 'ahorro' },
      { to: '/reportes', label: 'Reportes', icon: 'reportes' },
    ],
  },
  {
    title: 'Sistema',
    items: [{ to: '/configuracion', label: 'Configuración', icon: 'configuracion' }],
  },
]

const MOBILE_QUERY = '(max-width: 700px)'

function useIsMobile(): boolean {
  const [isMobile, setIsMobile] = useState(() => {
    if (typeof window === 'undefined' || typeof window.matchMedia !== 'function') {
      return false
    }
    return window.matchMedia(MOBILE_QUERY).matches
  })

  useEffect(() => {
    if (typeof window === 'undefined' || typeof window.matchMedia !== 'function') {
      return
    }
    const media = window.matchMedia(MOBILE_QUERY)
    const onChange = () => setIsMobile(media.matches)
    if (typeof media.addEventListener === 'function') {
      media.addEventListener('change', onChange)
      return () => media.removeEventListener('change', onChange)
    }
    media.addListener(onChange)
    return () => media.removeListener(onChange)
  }, [])

  return isMobile
}

function NavIcon({ name }: { name: NavIconName }) {
  const common = {
    viewBox: '0 0 24 24',
    fill: 'none',
    stroke: 'currentColor',
    strokeWidth: 1.7,
    strokeLinecap: 'round' as const,
    strokeLinejoin: 'round' as const,
    'aria-hidden': true,
  }
  switch (name) {
    case 'movimientos':
      return (
        <svg {...common}>
          <path d="M4 8h14l-3-3" />
          <path d="M20 16H6l3 3" />
        </svg>
      )
    case 'tarjetas':
      return (
        <svg {...common}>
          <rect x="3" y="5" width="18" height="14" rx="2" />
          <path d="M3 10h18" />
        </svg>
      )
    case 'compras':
      return (
        <svg {...common}>
          <path d="M5 8h14l-1 11H6L5 8Z" />
          <path d="M9 8V6a3 3 0 0 1 6 0v2" />
        </svg>
      )
    case 'deudas':
      return (
        <svg {...common}>
          <path d="M6 3h12v18l-3-2-3 2-3-2-3 2V3Z" />
          <path d="M9 8h6M9 12h6" />
        </svg>
      )
    case 'calendario':
      return (
        <svg {...common}>
          <rect x="3" y="5" width="18" height="16" rx="2" />
          <path d="M8 3v4M16 3v4M3 11h18" />
        </svg>
      )
    case 'presupuesto':
      return (
        <svg {...common}>
          <path d="M3 7h18v12H3z" />
          <path d="M3 11h18M16 15h2" />
        </svg>
      )
    case 'ahorro':
      return (
        <svg {...common}>
          <circle cx="12" cy="12" r="8" />
          <circle cx="12" cy="12" r="3" />
        </svg>
      )
    case 'reportes':
      return (
        <svg {...common}>
          <path d="M5 20V11M12 20V4M19 20v-7M2 20h20" />
        </svg>
      )
    case 'configuracion':
      return (
        <svg {...common}>
          <path d="M4 7h9M17 7h3M4 17h3M11 17h9" />
          <circle cx="15" cy="7" r="2" />
          <circle cx="9" cy="17" r="2" />
        </svg>
      )
    case 'more':
      return (
        <svg {...common}>
          <circle cx="5" cy="12" r="1" />
          <circle cx="12" cy="12" r="1" />
          <circle cx="19" cy="12" r="1" />
        </svg>
      )
  }
}

function MobileTabBar() {
  const location = useLocation()
  const [moreOpenFor, setMoreOpenFor] = useState<string | null>(null)
  const moreOpen = moreOpenFor === location.pathname
  const isMoreActive = MORE_GROUPS.some((group) =>
    group.items.some((item) => item.to === location.pathname),
  )

  useEffect(() => {
    if (!moreOpen) return
    const onKeyDown = (event: KeyboardEvent) => {
      if (event.key === 'Escape') setMoreOpenFor(null)
    }
    window.addEventListener('keydown', onKeyDown)
    const previousOverflow = document.body.style.overflow
    document.body.style.overflow = 'hidden'
    return () => {
      window.removeEventListener('keydown', onKeyDown)
      document.body.style.overflow = previousOverflow
    }
  }, [moreOpen])

  return (
    <>
      <nav className="mobile-tabbar" aria-label="Secciones principales">
        {MOBILE_PRIMARY.map((item) => (
          <NavLink
            key={item.to}
            to={item.to}
            className={({ isActive }) => `mobile-tab${isActive ? ' active' : ''}`}
          >
            <NavIcon name={item.icon} />
            <span>{item.label}</span>
          </NavLink>
        ))}
        <button
          type="button"
          className={`mobile-tab${isMoreActive ? ' active' : ''}`}
          aria-expanded={moreOpen}
          aria-haspopup="dialog"
          aria-current={isMoreActive ? 'page' : undefined}
          onClick={() => setMoreOpenFor(location.pathname)}
        >
          <NavIcon name="more" />
          <span>Más</span>
        </button>
      </nav>

      {moreOpen && (
        <div
          className="more-sheet-backdrop"
          onMouseDown={(event) => {
            if (event.target === event.currentTarget) setMoreOpenFor(null)
          }}
        >
          <div className="more-sheet" role="dialog" aria-modal="true" aria-label="Más secciones">
            <div className="more-sheet-head">
              <h3>Más</h3>
              <button
                type="button"
                className="icon-btn"
                aria-label="Cerrar"
                onClick={() => setMoreOpenFor(null)}
              >
                ×
              </button>
            </div>
            {MORE_GROUPS.map((group) => (
              <div key={group.title} className="more-sheet-group">
                <span className="eyebrow">{group.title}</span>
                <div className="more-sheet-links">
                  {group.items.map((item) => (
                    <NavLink
                      key={item.to}
                      to={item.to}
                      className={({ isActive }) => `more-sheet-link${isActive ? ' active' : ''}`}
                      onClick={() => setMoreOpenFor(null)}
                    >
                      <span className="more-sheet-icon">
                        <NavIcon name={item.icon} />
                      </span>
                      <span>{item.label}</span>
                    </NavLink>
                  ))}
                </div>
              </div>
            ))}
          </div>
        </div>
      )}
    </>
  )
}

export function Layout() {
  const { user, logout } = useAuth()
  const { theme, toggleTheme } = useTheme()
  const navigate = useNavigate()
  const location = useLocation()
  const navRef = useRef<HTMLElement>(null)
  const isMobile = useIsMobile()
  const online = useOnlineStatus()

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
  }, [location.pathname, isMobile])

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
          {!isMobile && (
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
          )}
        </div>
      </header>
      {!online && (
        <div className="offline-banner" role="status">
          Sin conexión. Podés navegar, pero para guardar cambios necesitás internet.
        </div>
      )}
      <main className="wrap">
        <Outlet />
      </main>
      {isMobile && <MobileTabBar />}
    </div>
  )
}
