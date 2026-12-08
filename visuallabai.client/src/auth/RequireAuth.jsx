import { Link, Navigate, useLocation } from 'react-router'
import { useAuth } from './AuthContext.js'

/** Shown by guards that sit outside the app frame (e.g. /settings), so it brings its own card. */
function GuardCard({ title, children }) {
  return (
    <div className="wallpaper auth-wallpaper">
      <main className="auth-card">
        <h1 className="large-title">{title}</h1>
        {children}
      </main>
    </div>
  )
}

/** Route guard. With `roles`, the user also needs one of them (the server enforces this too, NFR-SEC-02). */
export default function RequireAuth({ roles, children }) {
  const { user, ready, hasRole } = useAuth()
  const location = useLocation()

  if (!ready) return <div className="page-loading" aria-live="polite">Loading…</div>
  if (!user) {
    const returnUrl = location.pathname + location.search
    return <Navigate to={`/login?returnUrl=${encodeURIComponent(returnUrl)}`} replace />
  }
  if (roles && !hasRole(...roles)) {
    return (
      <GuardCard title="No Access">
        <p className="page-subtitle auth-lead">This page is for {roles.join(' or ').toLowerCase()}s. If you need access, ask your administrator.</p>
        <Link to="/" className="btn-filled btn-block btn-link auth-back">Back to the Visualizer</Link>
      </GuardCard>
    )
  }
  return children
}
