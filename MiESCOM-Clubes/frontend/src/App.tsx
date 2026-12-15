import { useEffect, useState } from 'react'
import { getGestionSession, type GestionSession } from './api/gestion'
import { SiteFooter } from './components/SiteFooter'
import { SiteHeader } from './components/SiteHeader'
import { LoginGestionPage } from './pages/LoginGestionPage'
import { PanelGestionPage } from './pages/PanelGestionPage'

export function App() {
  const [session, setSession] = useState<GestionSession | null | undefined>(undefined)

  useEffect(() => {
    const controller = new AbortController()
    getGestionSession(controller.signal)
      .then(setSession)
      .catch(() => {
        if (!controller.signal.aborted) {
          setSession(null)
        }
      })
    return () => controller.abort()
  }, [])

  if (session === undefined) {
    return null
  }

  return (
    <>
      <SiteHeader wide={Boolean(session)} />
      {session ? (
        <PanelGestionPage session={session} onSignedOut={() => setSession(null)} />
      ) : (
        <LoginGestionPage onSignedIn={setSession} />
      )}
      <SiteFooter />
    </>
  )
}

export default App
