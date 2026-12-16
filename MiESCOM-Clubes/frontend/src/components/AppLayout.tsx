import { useEffect, useRef, useState } from 'react'
import { NavLink, Outlet } from 'react-router'
import { logout, type GestionSession, type Session } from '../api/session'
import { ActivityIcon, CheckIcon, ClockIcon, CloseIcon, ListIcon, LogoutIcon, MenuIcon } from './icons'
import { SiteFooter } from './SiteFooter'
import { SiteHeader } from './SiteHeader'

// Para agregar una sección al menú: añadirla aquí y registrar su ruta en App.tsx.
const NAV_ALUMNO = [
  { to: '/actividades', label: 'Actividades', Icon: ActivityIcon },
  { to: '/mis-solicitudes', label: 'Mis solicitudes', Icon: ListIcon },
]
const NAV_RESPONSABLE = [
  { to: '/gestion/solicitudes', label: 'Solicitudes', Icon: ListIcon },
  { to: '/gestion/asistencia', label: 'Asistencia', Icon: CheckIcon },
  { to: '/gestion/horario', label: 'Horario', Icon: ClockIcon },
]
const NAV_ADMIN = [...NAV_RESPONSABLE, { to: '/gestion/semestres', label: 'Semestres', Icon: ActivityIcon }]

function navItems(session: Session) {
  if (session.tipo === 'alumno') {
    return NAV_ALUMNO
  }
  return session.rol === 'ADMIN' ? NAV_ADMIN : NAV_RESPONSABLE
}

const ROL_LABEL: Record<Exclude<GestionSession['rol'], 'ADMIN'>, string> = {
  PRESIDENTE: 'Presidente',
  PROFESOR: 'Profesor',
  PAE: 'PAE',
}

type AppLayoutProps = {
  session: Session
  onSignedOut: () => void
}

/** Segunda línea bajo el nombre: la boleta, el rol y su actividad, o "Administración". */
function descripcion(session: Session) {
  if (session.tipo === 'alumno') {
    return `Boleta ${session.boleta}`
  }
  return session.rol === 'ADMIN'
    ? 'Administración'
    : `${ROL_LABEL[session.rol]} · ${session.actividadNombre ?? 'sin actividad'}`
}

// Partículas que no cuentan para las iniciales ("María de la Luz" → "ML").
const NAME_PARTICLES = new Set(['de', 'del', 'la', 'las', 'los', 'y'])

function initials(name: string) {
  return name
    .split(/\s+/)
    .filter((word) => word && !NAME_PARTICLES.has(word.toLowerCase()))
    .slice(0, 2)
    .map((word) => word[0].toUpperCase())
    .join('')
}

/**
 * Estructura de las páginas con sesión: encabezado, menú lateral y contenido.
 * Desde 960 px el menú siempre está visible; en pantallas más chicas se abre con un botón.
 */
export function AppLayout({ session, onSignedOut }: AppLayoutProps) {
  const [isMenuOpen, setIsMenuOpen] = useState(false)
  const menuButtonRef = useRef<HTMLButtonElement>(null)
  const sidebarRef = useRef<HTMLElement>(null)

  // Al abrir el menú en pantallas chicas: el foco pasa al menú y Escape lo cierra.
  useEffect(() => {
    if (!isMenuOpen) {
      return
    }
    sidebarRef.current?.querySelector<HTMLElement>('a, button')?.focus()

    function handleKeyDown(event: KeyboardEvent) {
      if (event.key === 'Escape') {
        setIsMenuOpen(false)
        menuButtonRef.current?.focus()
      }
    }
    document.addEventListener('keydown', handleKeyDown)
    return () => document.removeEventListener('keydown', handleKeyDown)
  }, [isMenuOpen])

  function handleLogout() {
    logout()
    onSignedOut()
  }

  const menuButton = (
    <button
      ref={menuButtonRef}
      className="menu-button"
      type="button"
      aria-label={isMenuOpen ? 'Cerrar menú' : 'Abrir menú'}
      aria-expanded={isMenuOpen}
      aria-controls="menu-lateral"
      onClick={() => setIsMenuOpen((open) => !open)}
    >
      {isMenuOpen ? <CloseIcon /> : <MenuIcon />}
    </button>
  )

  return (
    <>
      <a className="skip-link" href="#contenido">
        Saltar al contenido
      </a>
      <SiteHeader wide barStart={menuButton} />

      <div className="app-body">
        <aside
          id="menu-lateral"
          ref={sidebarRef}
          className={`sidebar${isMenuOpen ? ' sidebar--open' : ''}`}
        >
          <div className="sidebar__content">
            <div className="sidebar__user">
              <span className="avatar" aria-hidden="true">
                {initials(session.nombre)}
              </span>
              <div className="sidebar__user-text">
                <p className="sidebar__name">{session.nombre}</p>
                <p className="sidebar__detail">{descripcion(session)}</p>
              </div>
            </div>

            <nav className="sidebar__nav" aria-label="Menú principal">
              <ul>
                {navItems(session).map(({ to, label, Icon }) => (
                  <li key={to}>
                    <NavLink className="nav-link" to={to} onClick={() => setIsMenuOpen(false)}>
                      <Icon className="nav-link__icon" />
                      {label}
                    </NavLink>
                  </li>
                ))}
              </ul>
            </nav>

            <div className="sidebar__footer">
              <button className="button button--block sidebar__logout" type="button" onClick={handleLogout}>
                <LogoutIcon className="button__icon" />
                Cerrar sesión
              </button>
            </div>
          </div>
        </aside>

        {isMenuOpen && (
          <div className="sidebar-backdrop" aria-hidden="true" onClick={() => setIsMenuOpen(false)} />
        )}

        <main id="contenido" className="main-content" tabIndex={-1}>
          <Outlet />
        </main>
      </div>
      <SiteFooter />
    </>
  )
}
