import { useEffect, useState } from 'react'
import { BrowserRouter } from 'react-router'
import { api, ApiError, errorMessage, getToken, setSessionExpiredHandler, setToken, TOKEN_KEY } from './api.ts'
import { AuthContext } from './auth.ts'
import { Note } from './components/ui.tsx'
import LoginPage from './pages/LoginPage.tsx'
import Shell from './Shell.tsx'
import type { Me } from './types.ts'

export default function App() {
  // undefined: still checking a saved session. null: nobody is logged in.
  const [me, setMe] = useState<Me | null | undefined>(() => (getToken() ? undefined : null))
  const [notice, setNotice] = useState<string>()
  // Set when the saved session could not be checked, for example because the server is down.
  const [unreachable, setUnreachable] = useState<string>()

  useEffect(() => {
    // The API answers 401 when the token expired or the user was deactivated.
    setSessionExpiredHandler(() => {
      setToken(null)
      setMe(null)
      setNotice('Tu sesión terminó. Vuelve a entrar.')
    })

    if (getToken()) {
      api
        .get<Me>('/me')
        .then(setMe)
        .catch((problem: unknown) => {
          // Only a 401 ends the session, and the handler above has already done it. After anything else the
          // session is kept, so the person does not have to log in again when the server comes back.
          if (!(problem instanceof ApiError && problem.status === 401)) setUnreachable(errorMessage(problem))
        })
    }

    // Every tab shares the saved session: when another one logs in or out, this one starts over,
    // so it never shows one person's data while acting as another.
    function followOtherTabs(event: StorageEvent) {
      if (event.key === TOKEN_KEY) window.location.assign('/')
    }
    window.addEventListener('storage', followOtherTabs)
    return () => window.removeEventListener('storage', followOtherTabs)
  }, [])

  function logout() {
    setToken(null)
    setNotice(undefined)
    window.history.replaceState(null, '', '/') // the next person starts at the panel
    setMe(null)
  }

  if (me === undefined) {
    if (!unreachable) return <p className="splash">Cargando…</p>
    return (
      <div className="splash">
        <div>
          <Note kind="error">{unreachable}</Note>
          <button type="button" className="button" onClick={() => window.location.reload()}>
            Reintentar
          </button>
        </div>
      </div>
    )
  }

  if (me === null) {
    return (
      <LoginPage
        notice={notice}
        onLoggedIn={(user) => {
          setNotice(undefined)
          setMe(user)
        }}
      />
    )
  }

  return (
    <AuthContext value={{ me, logout }}>
      <BrowserRouter>
        <Shell />
      </BrowserRouter>
    </AuthContext>
  )
}
