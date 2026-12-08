import { useEffect, useMemo, useRef, useState } from 'react'
import { Link, useParams } from 'react-router'
import { useLocalStorage } from '../lib/useLocalStorage.js'
import { Chevron, LogoIcon, SearchIcon, SidebarIcon, SubjectIcon } from './Icons.jsx'

const subjectMeta = (s) => [s.code ?? s.caption, `${s.topicCount} topics`].filter(Boolean).join(' · ')

/** Every whitespace-separated term must appear in the title or keywords (FR-NAV-04). */
function matches(topic, terms) {
  const hay = `${topic.title} ${topic.keywords ?? ''}`.toLowerCase()
  return terms.every((t) => hay.includes(t))
}

/**
 * Sidebar (FR-NAV-01…11). The subject being browsed is expanded at the top (Subject → Group → Topic);
 * the other subjects are listed underneath. Search filters across all subjects and auto-expands matches.
 */
export default function Sidebar({ tree, error, onRetry, rail, onToggleRail, onNavigate }) {
  const { subjectSlug, topicSlug } = useParams()
  const [query, setQuery] = useState('')
  const [browse, setBrowse] = useState(null) // { route, slug }: subject picked from the list
  const [expanded, setExpanded] = useLocalStorage('vl.sidebar.groups', {}) // FR-NAV-08
  const [subjectOpen, setSubjectOpen] = useState(true)
  const activeRef = useRef(null)

  const subjects = useMemo(() => tree?.subjects ?? [], [tree])
  const routeSubject = subjectSlug ?? subjects[0]?.slug
  const shownSlug = browse && browse.route === routeSubject ? browse.slug : routeSubject
  const shown = subjects.find((s) => s.slug === shownSlug) ?? subjects[0]

  const needle = query.trim().toLowerCase()
  const results = useMemo(() => {
    const terms = needle.split(/\s+/).filter(Boolean)
    if (terms.length === 0) return null
    return subjects
      .map((s) => ({
        ...s,
        groups: s.groups
          .map((g) => ({ ...g, topics: g.topics.filter((t) => matches(t, terms)) }))
          .filter((g) => g.topics.length > 0),
      }))
      .filter((s) => s.groups.length > 0)
  }, [subjects, needle])

  // FR-NAV-11: keep the open topic in view.
  useEffect(() => {
    activeRef.current?.scrollIntoView({ block: 'nearest' })
  }, [topicSlug, tree])

  const isGroupOpen = (g) =>
    expanded[g.id] ?? g.topics.some((t) => t.slug === topicSlug)

  const pickSubject = (slug) => {
    setBrowse({ route: routeSubject, slug })
    setSubjectOpen(true)
    setQuery('')
    if (rail) onToggleRail()
  }

  const topicLink = (s, t) => {
    const active = s.slug === subjectSlug && t.slug === topicSlug
    return (
      <Link key={t.slug} to={`/learn/${s.slug}/${t.slug}`} viewTransition
        ref={active ? activeRef : undefined}
        className={`nav-topic t${active ? ' is-active' : ''}`}
        aria-current={active ? 'page' : undefined}
        onClick={onNavigate}>
        <span className="nav-topic__title">{t.title}</span>
        {t.isDraft && <span className="nav-badge">Draft</span>}
      </Link>
    )
  }

  if (rail) {
    return (
      <nav aria-label="Topics" className="sidebar sidebar--rail glass">
        <button type="button" className="icon-btn" onClick={onToggleRail} aria-label="Expand sidebar">
          <SidebarIcon />
        </button>
        {subjects.map((s) => (
          <button key={s.slug} type="button" className={`rail-subject t${s.slug === shown?.slug ? ' is-current' : ''}`}
            onClick={() => pickSubject(s.slug)} aria-label={s.name} title={s.name}>
            <SubjectIcon iconKey={s.iconKey} />
          </button>
        ))}
      </nav>
    )
  }

  return (
    <nav aria-label="Topics" className="sidebar glass">
      <div className="sidebar__brand">
        <Link to="/" className="brand" onClick={onNavigate}><LogoIcon /><span>VisuaLab</span></Link>
        <button type="button" className="icon-btn sidebar__rail-toggle" onClick={onToggleRail} aria-label="Collapse sidebar">
          <SidebarIcon />
        </button>
      </div>

      <label className="search-field">
        <SearchIcon />
        <input type="search" aria-label="Search topics" placeholder="Search" value={query}
          onChange={(e) => setQuery(e.target.value)}
          onKeyDown={(e) => { if (e.key === 'Escape') setQuery('') }} />
      </label>

      <div className="sidebar__scroll">
        {error && (
          <div className="sidebar__error" role="alert">
            Couldn’t load topics. <button type="button" className="link-btn" onClick={onRetry}>Retry</button>
          </div>
        )}
        {!tree && !error && <div className="sidebar__loading" aria-live="polite">Loading topics…</div>}

        {results && (
          <div aria-live="polite">
            {results.length === 0 && <div className="sidebar__empty">No topics match “{query.trim()}”.</div>}
            {results.map((s) => (
              <div key={s.slug} className="nav-results">
                <div className="nav-subject-title">{s.shortName ?? s.name}</div>
                {s.groups.map((g) => (
                  <div key={g.id}>
                    <div className="nav-results__group">{g.name}</div>
                    {g.topics.map((t) => topicLink(s, t))}
                  </div>
                ))}
              </div>
            ))}
          </div>
        )}

        {!results && shown && (
          <>
            <button type="button" className="nav-subject-header" aria-expanded={subjectOpen}
              onClick={() => setSubjectOpen((o) => !o)}>
              <span className="nav-subject-title">{shown.name}</span>
              <span className={`chev-accent${subjectOpen ? '' : ' is-collapsed'}`}><Chevron dir="down" size={12} strokeWidth={2.8} /></span>
            </button>

            {subjectOpen && shown.groups.map((g) => {
              const open = isGroupOpen(g)
              return (
                <div key={g.id}>
                  <button type="button" className="nav-group t" aria-expanded={open} aria-controls={`grp-${g.id}`}
                    onClick={() => setExpanded((x) => ({ ...x, [g.id]: !open }))}>
                    <span className={`nav-group__chev${open ? ' is-open' : ''}`}><Chevron dir="right" /></span>
                    <span className="nav-group__name">{g.name}</span>
                    <span className="nav-group__count">{g.topics.length}</span>
                  </button>
                  {open && <div id={`grp-${g.id}`}>{g.topics.map((t) => topicLink(shown, t))}</div>}
                </div>
              )
            })}

            <div className="nav-section-title">Subjects</div>
            {subjects.filter((s) => s.slug !== shown.slug).map((s) => (
              <button key={s.slug} type="button" className="nav-subject t" onClick={() => pickSubject(s.slug)}>
                <SubjectIcon iconKey={s.iconKey} />
                <span className="nav-subject__text">
                  <span className="nav-subject__name">{s.shortName ?? s.name}</span>
                  <span className="nav-subject__meta">{subjectMeta(s)}</span>
                </span>
              </button>
            ))}
          </>
        )}
      </div>
    </nav>
  )
}
