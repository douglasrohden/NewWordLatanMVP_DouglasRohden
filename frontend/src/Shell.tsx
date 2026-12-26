import { Navigate, NavLink, Route, Routes } from 'react-router'
import { useAuth } from './auth.ts'
import { Logo } from './components/Logo.tsx'
import CategoriesPage from './pages/CategoriesPage.tsx'
import IncomesPage from './pages/IncomesPage.tsx'
import PanelPage from './pages/PanelPage.tsx'
import PaymentsPage from './pages/PaymentsPage.tsx'
import SimulatorPage from './pages/SimulatorPage.tsx'
import TimelinePage from './pages/TimelinePage.tsx'
import UsersPage from './pages/UsersPage.tsx'

// The frame around every page: the side menu and the area where the current page is drawn.
export default function Shell() {
  const { me, logout } = useAuth()
  const isAdmin = me.role === 'Admin'

  return (
    <div className="shell">
      <aside className="sidebar">
        <div className="brand">
          <Logo />
          <span>Horizonte</span>
        </div>

        <nav aria-label="Secciones">
          <NavLink to="/" end>
            Panel
          </NavLink>
          <NavLink to="/ingresos">Ingresos</NavLink>
          <NavLink to="/pagos">Pagos</NavLink>
          <NavLink to="/linea-de-tiempo">Línea de tiempo</NavLink>
          <NavLink to="/simulador">Simulador</NavLink>
          {isAdmin ? (
            <>
              <p className="nav-heading">Administración</p>
              <NavLink to="/categorias">Categorías</NavLink>
              <NavLink to="/usuarios">Usuarios</NavLink>
            </>
          ) : null}
        </nav>

        <div className="account">
          <p className="account-email">{me.email}</p>
          <p className="account-role">{me.role === 'Admin' ? 'Administrador' : 'Usuario'}</p>
          <button type="button" className="button on-dark" onClick={logout}>
            Salir
          </button>
        </div>
      </aside>

      <main className="content">
        <Routes>
          <Route path="/" element={<PanelPage />} />
          <Route path="/ingresos" element={<IncomesPage />} />
          <Route path="/pagos" element={<PaymentsPage />} />
          <Route path="/linea-de-tiempo" element={<TimelinePage />} />
          <Route path="/simulador" element={<SimulatorPage />} />
          {/* Hiding these pages is only a courtesy: the API is what refuses a regular user (403). */}
          <Route path="/categorias" element={isAdmin ? <CategoriesPage /> : <Navigate to="/" replace />} />
          <Route path="/usuarios" element={isAdmin ? <UsersPage /> : <Navigate to="/" replace />} />
          <Route path="*" element={<Navigate to="/" replace />} />
        </Routes>
      </main>
    </div>
  )
}
