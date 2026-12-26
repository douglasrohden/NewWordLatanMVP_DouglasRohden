import { useEffect, useState } from 'react'
import { BrowserRouter } from 'react-router'
import { api, ApiError, errorMessage, getToken, setSessionExpiredHandler, setToken, TOKEN_KEY } from './api.ts'
import { AuthContext } from './auth.ts'
import LoginPage from './pages/LoginPage.tsx'
import Shell from './Shell.tsx'
import type { Me } from './types.ts'

export default function App() {
  // undefined: still checking a saved session. null: nobody is logged in.
  const [me, setMe] = useState<Me | null | undefined>(() => (getToken() ? undefined : null))
  const [notice, setNotice] = useState<string>()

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
          // A 401 already left its own message. Anything else, such as a server that is down, must be said too.
          if (!(problem instanceof ApiError && problem.status === 401)) setNotice(errorMessage(problem))
          setMe(null)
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

  if (me === undefined) return <p className="splash">Cargando…</p>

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
