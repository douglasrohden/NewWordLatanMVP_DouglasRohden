import { useState } from 'react'
import { api, errorMessage } from '../api.ts'
import { useAuth } from '../auth.ts'
import { Chip, LoadStatus, Note, PageHeader } from '../components/ui.tsx'
import type { User } from '../types.ts'
import { useApi } from '../useApi.ts'

export default function UsersPage() {
  const { me } = useAuth()
  const { data: users, error, reload } = useApi<User[]>('/users')
  const [actionError, setActionError] = useState<string>()
  const [busy, setBusy] = useState(false)

  async function setActive(user: User, active: boolean) {
    if (!active && !window.confirm(`¿Desactivar a ${user.email}? No podrá entrar hasta que lo actives de nuevo.`)) return

    setBusy(true)
    try {
      await api.post(`/users/${user.id}/${active ? 'activate' : 'deactivate'}`)
      setActionError(undefined)
    } catch (problem) {
      setActionError(errorMessage(problem))
    } finally {
      setBusy(false)
    }
    reload()
  }

  return (
    <>
      <PageHeader title="Usuarios" lead="Un usuario desactivado no puede entrar. Sus datos se conservan y puedes activarlo de nuevo." />
      <LoadStatus error={error} loading={!users} />

      {users ? (
        <section className="card">
          <h2>Cuentas</h2>
          {actionError ? <Note kind="error">{actionError}</Note> : null}
          <div className="table-scroll">
            <table className="stack">
              <thead>
                <tr>
                  <th>Correo</th>
                  <th>Rol</th>
                  <th>Estado</th>
                  <th />
                </tr>
              </thead>
              <tbody>
                {users.map((user) => (
                  <tr key={user.id}>
                    <td className="row-title">{user.email}</td>
                    <td data-label="Rol">{user.role === 'Admin' ? 'Administrador' : 'Usuario'}</td>
                    <td data-label="Estado">{user.isActive ? <Chip kind="good">✓ Activo</Chip> : <Chip kind="neutral">Desactivado</Chip>}</td>
                    <td className="actions">
                      {user.email === me.email ? (
                        <span className="muted">Tu cuenta</span>
                      ) : (
                        <button type="button" className="button secondary small" disabled={busy} onClick={() => setActive(user, !user.isActive)}>
                          {user.isActive ? 'Desactivar' : 'Activar'}
                        </button>
                      )}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </section>
      ) : null}
    </>
  )
}
