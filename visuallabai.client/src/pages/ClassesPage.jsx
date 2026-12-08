import { useCallback, useEffect, useState } from 'react'
import { useOutletContext } from 'react-router'
import { api, formatJoinCode, isAbort } from '../api/client.js'
import { ROLES, useAuth } from '../auth/AuthContext.js'
import AccountMenu from '../components/AccountMenu.jsx'
import { MenuIcon } from '../components/Icons.jsx'

/** "2026–2027" during Jun–Dec 2026; "2025–2026" during Jan–May 2026 (Philippine school year starts mid-year). */
function currentSchoolYear(now = new Date()) {
  const start = now.getMonth() >= 5 ? now.getFullYear() : now.getFullYear() - 1
  return `${start}–${start + 1}`
}

const TERMS = ['1st Semester', '2nd Semester', 'Summer']

/** My Classes: instructors create sections and share join codes (FR-INS-01); students join with a code (FR-AUTH-03). */
export default function ClassesPage() {
  const { hasRole } = useAuth()
  const { openDrawer } = useOutletContext()
  const teaches = hasRole(ROLES.Instructor, ROLES.Administrator)
  const [data, setData] = useState(null)
  const [error, setError] = useState(null)
  const [reload, setReload] = useState(0)
  const refresh = useCallback(() => setReload((n) => n + 1), [])

  useEffect(() => { document.title = 'My Classes · VisuaLab AI' }, [])

  useEffect(() => {
    const ctrl = new AbortController()
    api.mySections(ctrl.signal)
      .then((d) => { setData(d); setError(null) })
      .catch((e) => { if (!isAbort(e)) setError(e) })
    return () => ctrl.abort()
  }, [reload])

  return (
    <div className="page">
      <header className="page-header">
        <div>
          <button type="button" className="icon-btn drawer-btn" onClick={openDrawer} aria-label="Open topics"><MenuIcon /></button>
          <h1 className="large-title">My Classes</h1>
          <p className="page-subtitle">
            {teaches ? 'Create sections, share join codes and see who has joined.' : 'Join your class with the code from your instructor.'}
          </p>
        </div>
        <div className="page-header__actions"><AccountMenu /></div>
      </header>

      <div className="page-body classes">
        {error && <div className="card notice" role="alert">{error.message}</div>}
        {!data && !error && <div className="page-loading">Loading…</div>}

        {data && teaches && (
          <section aria-labelledby="teaching-h">
            <h2 className="list-header" id="teaching-h">Teaching</h2>
            {data.teaching.length === 0 && <div className="list"><div className="list-row muted">No sections yet. Create one below.</div></div>}
            <div className="section-cards">
              {data.teaching.map((s) => <TeachingCard key={s.id} section={s} onChanged={refresh} />)}
            </div>
            <CreateSectionForm onCreated={refresh} />
          </section>
        )}

        {data && (
          <section aria-labelledby="enrolled-h">
            <h2 className="list-header" id="enrolled-h">{teaches ? 'Enrolled' : 'My Sections'}</h2>
            <div className="list">
              {data.enrolled.map((s) => (
                <div key={s.id} className="list-row">
                  <div className="row-text">
                    <div className="row-title">{s.name} · {s.subjectName}</div>
                    <div className="row-sub">{s.schoolYear} · {s.term} · {s.instructorName}</div>
                  </div>
                </div>
              ))}
              <JoinForm onJoined={refresh} />
            </div>
            <p className="list-footer">Joining a class lets your instructor assign topics and see your progress.</p>
          </section>
        )}
      </div>
    </div>
  )
}

function JoinForm({ onJoined }) {
  const [code, setCode] = useState('')
  const [msg, setMsg] = useState(null)
  const [busy, setBusy] = useState(false)

  const submit = async (e) => {
    e.preventDefault()
    setBusy(true)
    setMsg(null)
    try {
      const s = await api.joinSection(code)
      setMsg({ ok: true, text: `Joined ${s.name} · ${s.subjectName}.` })
      setCode('')
      onJoined()
    } catch (err) {
      setMsg({ ok: false, text: err.message })
    } finally {
      setBusy(false)
    }
  }

  return (
    <form className="list-row join-row" onSubmit={submit}>
      <label className="join-row__field">
        <span className="visually-hidden">Class join code</span>
        <input className="mono" value={code} onChange={(e) => setCode(e.target.value)} placeholder="Join code, e.g. K7M-Q2P"
          autoCapitalize="characters" spellCheck="false" maxLength={9} />
      </label>
      <button type="submit" className="btn-filled" disabled={busy || code.trim().length < 6}>Join</button>
      {msg && <div role="status" className={msg.ok ? 'join-row__ok' : 'join-row__err'}>{msg.text}</div>}
    </form>
  )
}

function TeachingCard({ section, onChanged }) {
  const [confirming, setConfirming] = useState(false)
  const [rosterOpen, setRosterOpen] = useState(false)
  const [roster, setRoster] = useState(null)
  const [error, setError] = useState('')

  const regenerate = async () => {
    setConfirming(false)
    try { await api.newJoinCode(section.id); onChanged() } catch (e) { setError(e.message) }
  }

  const toggleRoster = async () => {
    const next = !rosterOpen
    setRosterOpen(next)
    if (next && !roster) {
      try { setRoster(await api.roster(section.id)) } catch (e) { setError(e.message) }
    }
  }

  return (
    <article className="card section-card">
      <div className="section-card__head">
        <div>
          <h3 className="section-card__title">{section.name}</h3>
          <div className="row-sub">{section.subjectName} · {section.schoolYear} · {section.term}</div>
        </div>
        <div className="join-code" aria-label={`Join code ${formatJoinCode(section.joinCode)}`}>
          <span className="join-code__label">Join code</span>
          <span className="join-code__value">{formatJoinCode(section.joinCode)}</span>
        </div>
      </div>
      <div className="section-card__actions">
        <button type="button" className="btn-tinted" onClick={toggleRoster} aria-expanded={rosterOpen}>
          {section.studentCount} {section.studentCount === 1 ? 'student' : 'students'}
        </button>
        {!confirming && <button type="button" className="btn-plain" onClick={() => setConfirming(true)}>New Code…</button>}
        {confirming && (
          <span className="confirm-inline" role="group" aria-label="Confirm new join code">
            <span className="row-sub">The old code will stop working.</span>
            <button type="button" className="btn-plain" onClick={() => setConfirming(false)}>Cancel</button>
            <button type="button" className="btn-tinted btn-tinted--warn" onClick={regenerate}>Replace Code</button>
          </span>
        )}
      </div>
      {error && <p className="form-error" role="alert">{error}</p>}
      {rosterOpen && (
        <div className="roster">
          {!roster && <div className="row-sub">Loading…</div>}
          {roster?.length === 0 && <div className="row-sub">Nobody has joined yet. Share the code above.</div>}
          {roster?.map((r) => (
            <div key={r.userId} className="roster__row">
              <span>{r.fullName}</span>
              <span className="row-sub">{r.studentNo ?? r.email}</span>
            </div>
          ))}
        </div>
      )}
    </article>
  )
}

function CreateSectionForm({ onCreated }) {
  const { tree } = useOutletContext()
  const [form, setForm] = useState(() => ({ subjectSlug: '', name: '', schoolYear: currentSchoolYear(), term: TERMS[0] }))
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)
  const set = (k) => (e) => setForm((f) => ({ ...f, [k]: e.target.value }))
  const subjectSlug = form.subjectSlug || tree?.subjects[0]?.slug || ''

  const submit = async (e) => {
    e.preventDefault()
    setBusy(true)
    setError('')
    try {
      await api.createSection({ ...form, subjectSlug })
      setForm((f) => ({ ...f, name: '' }))
      onCreated()
    } catch (err) {
      setError(err.message)
    } finally {
      setBusy(false)
    }
  }

  return (
    <form onSubmit={submit} className="create-section" aria-labelledby="create-h">
      <h2 className="list-header" id="create-h">New Section</h2>
      <div className="list form-list">
        <label className="list-row form-row">
          <span className="form-row__label">Subject</span>
          <select value={subjectSlug} onChange={set('subjectSlug')}>
            {tree?.subjects.map((s) => <option key={s.slug} value={s.slug}>{s.name}</option>)}
          </select>
        </label>
        <label className="list-row form-row">
          <span className="form-row__label">Section</span>
          <input value={form.name} onChange={set('name')} placeholder="e.g. BSIT 2A" maxLength={80} />
        </label>
        <label className="list-row form-row">
          <span className="form-row__label">School Year</span>
          <input value={form.schoolYear} onChange={set('schoolYear')} maxLength={20} />
        </label>
        <label className="list-row form-row">
          <span className="form-row__label">Term</span>
          <select value={form.term} onChange={set('term')}>
            {TERMS.map((t) => <option key={t}>{t}</option>)}
          </select>
        </label>
      </div>
      {error && <p className="form-error" role="alert">{error}</p>}
      <div className="create-section__actions">
        <button type="submit" className="btn-filled" disabled={busy || !form.name.trim()}>Create Section</button>
      </div>
    </form>
  )
}
