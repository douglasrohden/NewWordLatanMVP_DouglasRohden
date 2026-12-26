import { useState } from 'react'
import { Navigate, NavLink, Route, Routes } from 'react-router'
import { useAuth } from './auth.ts'
import { Icon } from './components/Icon.tsx'
import { Logo } from './components/Logo.tsx'
import CategoriesPage from './pages/CategoriesPage.tsx'
import IncomesPage from './pages/IncomesPage.tsx'
import PanelPage from './pages/PanelPage.tsx'
import PaymentsPage from './pages/PaymentsPage.tsx'
import SimulatorPage from './pages/SimulatorPage.tsx'
import TimelinePage from './pages/TimelinePage.tsx'
import UsersPage from './pages/UsersPage.tsx'

// The frame around every page: the menu and the area where the current page is drawn.
// On a wide screen the menu is a column at the side. On a narrow one it is hidden until the button
// of the top bar is pressed; index.css decides which of the two applies.
export default function Shell() {
  const { me, logout } = useAuth()
  const isAdmin = me.role === 'Admin'
  const [menuOpen, setMenuOpen] = useState(false)
  const closeMenu = () => setMenuOpen(false)

  return (
    <div className={menuOpen ? 'shell menu-open' : 'shell'} onKeyDown={(event) => event.key === 'Escape' && closeMenu()}>
      <header className="topbar">
        <div className="brand">
          <Logo />
          <span>Horizonte</span>
        </div>
        <button type="button" className="menu-toggle" aria-expanded={menuOpen} aria-controls="menu" onClick={() => setMenuOpen(!menuOpen)}>
          <Icon name={menuOpen ? 'close' : 'menu'} />
          {menuOpen ? 'Cerrar' : 'Menú'}
        </button>
      </header>

      <aside id="menu" className="sidebar">
        <div className="brand">
          <Logo />
          <span>Horizonte</span>
        </div>

        {/* A click on any link reaches the nav too, and that closes the menu */}
        <nav aria-label="Secciones" onClick={closeMenu}>
          <NavLink to="/" end>
            <Icon name="panel" />
            Panel
          </NavLink>
          <NavLink to="/ingresos">
            <Icon name="incomes" />
            Ingresos
          </NavLink>
          <NavLink to="/pagos">
            <Icon name="payments" />
            Pagos
          </NavLink>
          <NavLink to="/linea-de-tiempo">
            <Icon name="timeline" />
            Línea de tiempo
          </NavLink>
          <NavLink to="/simulador">
            <Icon name="simulator" />
            Simulador
          </NavLink>
          {isAdmin ? (
            <>
              <p className="nav-heading">Administración</p>
              <NavLink to="/categorias">
                <Icon name="categories" />
                Categorías
              </NavLink>
              <NavLink to="/usuarios">
                <Icon name="users" />
                Usuarios
              </NavLink>
            </>
          ) : null}
        </nav>

        <div className="account">
          <span className="avatar" aria-hidden="true">
            {me.email.charAt(0).toUpperCase()}
          </span>
          <p className="account-email">{me.email}</p>
          <p className="account-role">{me.role === 'Admin' ? 'Administrador' : 'Usuario'}</p>
          <button type="button" className="button on-dark" onClick={logout}>
            Salir
          </button>
        </div>
      </aside>

      {/* The dark layer over the page while the menu is open; a tap on it closes the menu */}
      <div className="backdrop" onClick={closeMenu} />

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
