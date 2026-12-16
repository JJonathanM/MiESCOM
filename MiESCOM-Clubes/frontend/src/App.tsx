import { Fragment, startTransition, useEffect, useState } from 'react'
import { Navigate, Route, Routes, useMatch, useNavigate } from 'react-router'
import { setSessionLostHandler } from './api/http'
import { getCurrentSession, type Session } from './api/session'
import type { Notice } from './components/Alert'
import { AppLayout } from './components/AppLayout'
import { PublicLayout } from './components/PublicLayout'
import { SessionTimeout } from './components/SessionTimeout'
import { VistaPreviaBar } from './components/VistaPreviaBar'
import { ActividadesPage } from './pages/ActividadesPage'
import { AsistenciaPage } from './pages/AsistenciaPage'
import { CambioObligatorioPage } from './pages/CambioObligatorioPage'
import { HorarioPage } from './pages/HorarioPage'
import { LoginAlumnoPage } from './pages/LoginAlumnoPage'
import { LoginGestionPage } from './pages/LoginGestionPage'
import { MisSolicitudesPage } from './pages/MisSolicitudesPage'
import { RegistroPage } from './pages/RegistroPage'
import { SemestresPage } from './pages/SemestresPage'
import { SolicitudesPage } from './pages/SolicitudesPage'
import { VistaPreviaPage } from './pages/VistaPreviaPage'

type State =
  | { status: 'checking' }
  | { status: 'signed-out'; notice?: Notice }
  | { status: 'signed-in'; session: Session }

const INACTIVITY_NOTICE: Notice = {
  tone: 'info',
  message: 'Tu sesión se cerró por inactividad. Vuelve a iniciar sesión.',
}
const SESSION_LOST_NOTICE: Notice = {
  tone: 'info',
  message: 'Tu sesión terminó. Vuelve a iniciar sesión.',
}

function App() {
  const [state, setState] = useState<State>({ status: 'checking' })
  const navigate = useNavigate()
  const enVistaPrevia = useMatch('/vista-previa') !== null

  useEffect(() => {
    const controller = new AbortController()

    getCurrentSession(controller.signal)
      .then((session) => setState(session ? { status: 'signed-in', session } : { status: 'signed-out' }))
      .catch(() => {
        if (!controller.signal.aborted) {
          setState({
            status: 'signed-out',
            notice: { tone: 'error', message: 'No se pudo conectar con el servidor. Intenta de nuevo.' },
          })
        }
      })

    return () => controller.abort()
  }, [])

  useEffect(() => {
    setSessionLostHandler(() => setState({ status: 'signed-out', notice: SESSION_LOST_NOTICE }))
    return () => setSessionLostHandler(undefined)
  }, [])

  if (state.status === 'checking') {
    return null
  }

  const signIn = (session: Session) => setState({ status: 'signed-in', session })
  const signOut = (notice?: Notice) => setState({ status: 'signed-out', notice })

  // Solo en desarrollo, con o sin sesión: entra como cada rol con un clic.
  if (import.meta.env.DEV && enVistaPrevia) {
    return (
      <PublicLayout>
        <VistaPreviaPage
          onSignedIn={(session) =>
            startTransition(() => {
              navigate('/gestion/solicitudes')
              signIn(session)
            })
          }
        />
      </PublicLayout>
    )
  }

  // Sin sesión: las direcciones de /gestion piden la cuenta de gestión; las demás, la de alumno.
  // Al entrar se conserva la dirección que se pidió.
  if (state.status === 'signed-out') {
    return (
      <PublicLayout>
        <Routes>
          <Route path="/registro" element={<RegistroPage />} />
          <Route path="/gestion/*" element={<LoginGestionPage notice={state.notice} onSignedIn={signIn} />} />
          <Route path="*" element={<LoginAlumnoPage notice={state.notice} onSignedIn={signIn} />} />
        </Routes>
      </PublicLayout>
    )
  }

  const { session } = state
  const sessionTimeout = (
    <SessionTimeout timeoutMs={session.idleTimeoutMs} onExpire={() => signOut(INACTIVITY_NOTICE)} />
  )

  // Con la contraseña temporal solo se puede cambiarla; los dos servicios también lo exigen.
  if (session.tipo === 'alumno' && session.mustChangePassword) {
    return (
      <>
        <CambioObligatorioPage
          session={session}
          onChanged={(updated) => {
            // Juntos en una transición: si la sesión cambiara antes que la dirección, la ruta "*"
            // redirigiría por su cuenta y se perdería el aviso.
            startTransition(() => {
              navigate('/actividades', {
                replace: true,
                state: { notice: { tone: 'success', message: 'Listo. Tu contraseña se actualizó.' } },
              })
              signIn(updated)
            })
          }}
          onSignedOut={() => signOut()}
        />
        {sessionTimeout}
      </>
    )
  }

  // Al cambiar de cuenta se vuelve a montar todo, para que ninguna página conserve datos de la anterior.
  return (
    <Fragment key={session.tipo === 'alumno' ? session.boleta : session.correo}>
      {import.meta.env.DEV && <VistaPreviaBar session={session} onCambio={signIn} />}
      <Routes>
        <Route element={<AppLayout session={session} onSignedOut={() => signOut()} />}>
          {session.tipo === 'alumno' ? (
            <>
              <Route path="/actividades" element={<ActividadesPage />} />
              <Route path="/mis-solicitudes" element={<MisSolicitudesPage />} />
              <Route path="*" element={<Navigate to="/actividades" replace />} />
            </>
          ) : (
            <>
              <Route path="/gestion/solicitudes" element={<SolicitudesPage session={session} />} />
              <Route path="/gestion/asistencia" element={<AsistenciaPage />} />
              <Route path="/gestion/horario" element={<HorarioPage />} />
              {session.rol === 'ADMIN' && <Route path="/gestion/semestres" element={<SemestresPage />} />}
              <Route path="*" element={<Navigate to="/gestion/solicitudes" replace />} />
            </>
          )}
        </Route>
      </Routes>
      {sessionTimeout}
    </Fragment>
  )
}

export default App
