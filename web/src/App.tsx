import { Link, Route, Routes } from 'react-router-dom'
import { Layout } from './components/Layout'
import { RequireAuth } from './components/ui'
import AgendaPage from './pages/AgendaPage'
import { AuthPage } from './pages/AuthPages'
import AvailabilityPage from './pages/AvailabilityPage'
import BookingPage from './pages/BookingPage'
import MatchesPage from './pages/MatchesPage'
import MyBookingsPage from './pages/MyBookingsPage'

export default function App() {
  return (
    <Routes>
      <Route element={<Layout />}>
        <Route index element={<AvailabilityPage />} />
        <Route path="login" element={<AuthPage mode="login" />} />
        <Route path="register" element={<AuthPage mode="register" />} />
        <Route path="matches" element={<RequireAuth><MatchesPage /></RequireAuth>} />
        <Route path="bookings" element={<RequireAuth><MyBookingsPage /></RequireAuth>} />
        <Route path="bookings/:id" element={<RequireAuth><BookingPage /></RequireAuth>} />
        <Route path="owner" element={<RequireAuth><AgendaPage /></RequireAuth>} />
        <Route path="*" element={<section><h1>Not found</h1><Link to="/">Back to the courts</Link></section>} />
      </Route>
    </Routes>
  )
}
