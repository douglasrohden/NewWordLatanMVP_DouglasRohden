import { useState } from 'react'
import type { SubmitEvent } from 'react'
import { api, noErrors, setToken, toFormErrors } from '../api.ts'
import type { FormErrors } from '../api.ts'
import { Logo } from '../components/Logo.tsx'
import { Field, Note } from '../components/ui.tsx'
import type { Me } from '../types.ts'

export default function LoginPage({ notice, onLoggedIn }: { notice?: string; onLoggedIn: (me: Me) => void }) {
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const [errors, setErrors] = useState<FormErrors>(noErrors)
  const [busy, setBusy] = useState(false)

  async function handleSubmit(event: SubmitEvent<HTMLFormElement>) {
    event.preventDefault()
    setBusy(true)
    try {
      const { token } = await api.post<{ token: string }>('/auth/login', { email, password })
      setToken(token)
      onLoggedIn(await api.get<Me>('/me'))
    } catch (error) {
      setErrors(toFormErrors(error))
      setBusy(false)
    }
  }

  return (
    <div className="login">
      <section className="login-sky">
        <div className="brand">
          <Logo />
          <span>Horizonte</span>
        </div>
        <p className="login-tagline">Mira tus próximos 90 días antes de que venzan los pagos.</p>
        <div className="sunrise" aria-hidden="true" />
      </section>

      <main className="login-panel">
        {/* noValidate: the API validates, and its errors are shown next to each field */}
        <form className="login-form" onSubmit={handleSubmit} noValidate>
          <h1>Entrar</h1>
          {notice ? <Note>{notice}</Note> : null}
          <Field label="Correo" errors={errors.fields.email}>
            <input type="email" autoComplete="username" value={email} onChange={(event) => setEmail(event.target.value)} autoFocus />
          </Field>
          <Field label="Contraseña" errors={errors.fields.password}>
            <input type="password" autoComplete="current-password" value={password} onChange={(event) => setPassword(event.target.value)} />
          </Field>
          {errors.message ? <Note kind="error">{errors.message}</Note> : null}
          <button className="button" disabled={busy}>
            {busy ? 'Entrando…' : 'Entrar'}
          </button>
        </form>
      </main>
    </div>
  )
}
