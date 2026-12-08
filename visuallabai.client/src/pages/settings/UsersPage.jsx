import { useEffect, useState } from 'react'
import { api, isAbort } from '../../api/client.js'
import { ROLES, useAuth } from '../../auth/AuthContext.js'
import { SearchIcon } from '../../components/Icons.jsx'

const PAGE_SIZE = 50
const ROLE_ORDER = [ROLES.Student, ROLES.Instructor, ROLES.Administrator]
const ROLE_SHORT = { Student: 'Student', Instructor: 'Instructor', Administrator: 'Admin' }

/** Users & roles (FR-ADM-03): search, toggle roles, deactivate accounts. */
export default function UsersPage() {
  const { user: me } = useAuth()
  const [search, setSearch] = useState('')
  const [query, setQuery] = useState('')
  const [pages, setPages] = useState(1)
  const [data, setData] = useState(null)
  const [error, setError] = useState('')
  const [rowError, setRowError] = useState({})

  useEffect(() => { document.title = 'Users · Settings · VisuaLab AI' }, [])

  // Debounce typing into the search box.
  useEffect(() => {
    const t = setTimeout(() => { setQuery(search.trim()); setPages(1) }, 250)
    return () => clearTimeout(t)
  }, [search])

  useEffect(() => {
    const ctrl = new AbortController()
    api.users({ search: query, page: 1, pageSize: PAGE_SIZE * pages }, ctrl.signal)
      .then((d) => { setData(d); setError('') })
      .catch((e) => { if (!isAbort(e)) setError(e.message) })
    return () => ctrl.abort()
  }, [query, pages])

  const replace = (u) => setData((d) => ({ ...d, items: d.items.map((x) => (x.id === u.id ? u : x)) }))

  const update = async (u, action) => {
    setRowError((r) => ({ ...r, [u.id]: '' }))
    try { replace(await action()) } catch (e) { setRowError((r) => ({ ...r, [u.id]: e.message })) }
  }

  const toggleRole = (u, role) => {
    const roles = u.roles.includes(role) ? u.roles.filter((r) => r !== role) : [...u.roles, role]
    update(u, () => api.setUserRoles(u.id, roles))
  }

  return (
    <div className="settings-page">
      <h1 className="large-title">Users &amp; Sections</h1>
      <p className="settings-lead">
        Give instructors their role here after they register. Deactivated accounts are signed out within a minute
        and can’t sign in again until reactivated. Sections are managed by instructors under My Classes.
      </p>

      <label className="search-field search-field--page">
        <SearchIcon />
        <input type="search" aria-label="Search users" placeholder="Search by name, email or student number"
          value={search} onChange={(e) => setSearch(e.target.value)} />
      </label>

      <h2 className="list-header">{data ? `${data.total} ${data.total === 1 ? 'user' : 'users'}` : 'Users'}</h2>
      {error && <div className="card notice" role="alert">{error}</div>}
      <div className="list users-list">
        {!data && !error && <div className="list-row muted">Loading…</div>}
        {data?.items.length === 0 && <div className="list-row muted">No users match “{query}”.</div>}
        {data?.items.map((u) => (
          <div key={u.id} className={`list-row user-row${u.isActive ? '' : ' is-inactive'}`}>
            <div className="row-text">
              <div className="row-title">{u.fullName}{u.id === me?.id && <span className="you-badge">You</span>}</div>
              <div className="row-sub">{u.email}{u.studentNo ? ` · ${u.studentNo}` : ''}{u.isActive ? '' : ' · Deactivated'}</div>
              {rowError[u.id] && <div className="form-error" role="alert">{rowError[u.id]}</div>}
            </div>
            <div className="role-toggles" role="group" aria-label={`Roles for ${u.fullName}`}>
              {ROLE_ORDER.map((r) => (
                <button key={r} type="button" className="role-pill t" aria-pressed={u.roles.includes(r)}
                  onClick={() => toggleRole(u, r)}>
                  {ROLE_SHORT[r]}
                </button>
              ))}
            </div>
            <button type="button" className="switch" role="switch" aria-checked={u.isActive}
              aria-label={`${u.fullName} account active`} disabled={u.id === me?.id}
              onClick={() => update(u, () => api.setUserActive(u.id, !u.isActive))} />
          </div>
        ))}
      </div>
      {data && data.items.length < data.total && (
        <button type="button" className="btn-tinted load-more" onClick={() => setPages((p) => p + 1)}>Show More</button>
      )}
      <p className="list-footer">Only administrators can see this page. Role changes take effect within a minute.</p>
    </div>
  )
}
