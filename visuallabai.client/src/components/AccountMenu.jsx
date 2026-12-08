import { useEffect, useRef, useState } from 'react'
import { Link, useLocation, useNavigate } from 'react-router'
import { ROLES, useAuth } from '../auth/AuthContext.js'

const initials = (name) =>
  name.split(/\s+/).filter(Boolean).slice(0, 2).map((p) => p[0].toUpperCase()).join('') || '?'

const roleLabel = (roles) =>
  roles.includes(ROLES.Administrator) ? 'Administrator' : roles.includes(ROLES.Instructor) ? 'Instructor' : 'Student'

/** Avatar button + glass pull-down menu (design handoff §8: aria-haspopup / aria-expanded, menu items). */
export default function AccountMenu() {
  const { user, ready, signOut, hasRole } = useAuth()
  const [open, setOpen] = useState(false)
  const rootRef = useRef(null)
  const location = useLocation()
  const navigate = useNavigate()

  useEffect(() => {
    if (!open) return
    const onDown = (e) => { if (!rootRef.current?.contains(e.target)) setOpen(false) }
    const onKey = (e) => { if (e.key === 'Escape') setOpen(false) }
    document.addEventListener('pointerdown', onDown)
    document.addEventListener('keydown', onKey)
    return () => { document.removeEventListener('pointerdown', onDown); document.removeEventListener('keydown', onKey) }
  }, [open])

  if (!ready) return <span className="avatar avatar--placeholder" aria-hidden="true" />

  if (!user) {
    const returnUrl = encodeURIComponent(location.pathname + location.search)
    return <Link className="btn-tinted btn-link" to={`/login?returnUrl=${returnUrl}`}>Sign in</Link>
  }

  const close = () => setOpen(false)

  return (
    <div className="account" ref={rootRef}>
      <button type="button" className="avatar avatar--button" aria-haspopup="menu" aria-expanded={open}
        aria-label={`Account: ${user.fullName}`} onClick={() => setOpen((o) => !o)}>
        {initials(user.fullName)}
      </button>
      {open && (
        <div className="menu glass account__menu" role="menu" aria-label="Account">
          <div className="menu__header">
            <div className="menu__title">{user.fullName}</div>
            <div className="menu__sub">{user.email}</div>
            <div className="menu__sub">{roleLabel(user.roles)}</div>
          </div>
          <div className="menu__gap" />
          <Link role="menuitem" className="menu__item" to="/classes" onClick={close}>My Classes</Link>
          {hasRole(ROLES.Administrator) && (
            <Link role="menuitem" className="menu__item" to="/settings/users" onClick={close}>Settings</Link>
          )}
          <div className="menu__gap" />
          <button type="button" role="menuitem" className="menu__item menu__item--danger"
            onClick={async () => { close(); await signOut(); navigate('/') }}>
            Sign Out
          </button>
        </div>
      )}
    </div>
  )
}
