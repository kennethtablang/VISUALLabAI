import { useEffect } from 'react'
import { Link, useOutletContext, useParams } from 'react-router'
import AccountMenu from '../components/AccountMenu.jsx'
import { Chevron, MenuIcon } from '../components/Icons.jsx'
import NotFoundPage from './NotFoundPage.jsx'

/** Subject overview: one grouped inset list per topic group. */
export default function SubjectPage() {
  const { subjectSlug } = useParams()
  const { tree, openDrawer } = useOutletContext()
  const subject = tree?.subjects.find((s) => s.slug === subjectSlug)

  useEffect(() => {
    if (subject) document.title = `${subject.name} · VisuaLab AI`
  }, [subject])

  if (!tree) return <div className="page-loading" aria-live="polite">Loading…</div>
  if (!subject) return <NotFoundPage message="That subject doesn’t exist." />

  return (
    <div className="page">
      <header className="page-header">
        <div>
          <button type="button" className="icon-btn drawer-btn" onClick={openDrawer} aria-label="Open topics"><MenuIcon /></button>
          <h1 className="large-title">{subject.name}</h1>
          <p className="page-subtitle">
            {[subject.code, subject.caption, `${subject.topicCount} topics`].filter(Boolean).join(' · ')}
          </p>
        </div>
        <div className="page-header__actions"><AccountMenu /></div>
      </header>
      <div className="page-body subject-groups">
        {subject.groups.map((g) => (
          <section key={g.id} id={`group-${g.id}`} aria-labelledby={`group-h-${g.id}`}>
            <h2 className="list-header" id={`group-h-${g.id}`}>{g.name}</h2>
            <div className="list">
              {g.topics.map((t) => (
                <Link key={t.slug} to={`/learn/${subject.slug}/${t.slug}`} viewTransition className="list-row list-row--link">
                  <span className="list-row__title">{t.title}</span>
                  {t.isDraft && <span className="nav-badge">Draft</span>}
                  {!t.hasVisualizer && <span className="list-row__detail">Coming soon</span>}
                  <span className="list-row__chev"><Chevron size={12} strokeWidth={2.6} /></span>
                </Link>
              ))}
            </div>
          </section>
        ))}
      </div>
    </div>
  )
}
