import { NavLink, Outlet } from 'react-router-dom'
import { useAuth } from '../auth/AuthContext'

export function Layout() {
  const { player, isOwner, logout } = useAuth()
  return (
    <>
      <header className="topbar">
        <NavLink to="/" className="brand">
          <span className="brand-ball" aria-hidden="true" /> Padel Booking
        </NavLink>
        <nav aria-label="Main">
          <NavLink to="/" end>Courts</NavLink>
          <NavLink to="/matches">Matches</NavLink>
          {player && <NavLink to="/bookings">My bookings</NavLink>}
          {isOwner && <NavLink to="/owner">Agenda</NavLink>}
        </nav>
        <div className="account">
          {player ? (
            <>
              <span className="muted">{player.name}</span>
              <button type="button" className="link" onClick={logout}>Sign out</button>
            </>
          ) : (
            <>
              <NavLink to="/login">Sign in</NavLink>
              <NavLink to="/register" className="button button-small">Join</NavLink>
            </>
          )}
        </div>
      </header>
      <main>
        <Outlet />
      </main>
      <footer className="footer muted">Demo club in Elche. Times are club time (Madrid).</footer>
    </>
  )
}
