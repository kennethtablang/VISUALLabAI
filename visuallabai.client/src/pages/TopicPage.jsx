import { useEffect, useState } from 'react'
import { Link, useOutletContext, useParams, useSearchParams } from 'react-router'
import { api, isAbort } from '../api/client.js'
import AccountMenu from '../components/AccountMenu.jsx'
import { Chevron, MenuIcon, MonitorIcon } from '../components/Icons.jsx'
import Segmented from '../components/Segmented.jsx'
import { getRendererModule } from '../visualizer/renderers/index.js'
import VisualizerWorkspace from '../visualizer/VisualizerWorkspace.jsx'
import NotFoundPage from './NotFoundPage.jsx'

const MODES = [
  { value: 'Explore', label: 'Explore' },
  { value: 'Predict', label: 'Predict', disabled: true, title: 'Predict Mode is coming in Phase 2' },
  { value: 'Quiz', label: 'Quiz', disabled: true, title: 'Quiz Mode is coming in a later phase' },
  { value: 'Present', label: 'Present' },
]

/** /learn/{subjectSlug}/{topicSlug}?step={n} (FR-NAV-09). */
export default function TopicPage() {
  const { subjectSlug, topicSlug } = useParams()
  const [search] = useSearchParams()
  const { presenting, setPresenting, openDrawer } = useOutletContext()
  const key = `${subjectSlug}/${topicSlug}`
  const [loaded, setLoaded] = useState({ key: null, topic: null, error: null })

  useEffect(() => {
    const ctrl = new AbortController()
    api.topic(subjectSlug, topicSlug, ctrl.signal)
      .then((topic) => setLoaded({ key, topic, error: null }))
      .catch((error) => { if (!isAbort(error)) setLoaded({ key, topic: null, error }) })
    return () => ctrl.abort()
  }, [key, subjectSlug, topicSlug])

  const topic = loaded.key === key ? loaded.topic : null
  const error = loaded.key === key ? loaded.error : null

  useEffect(() => {
    if (topic) document.title = `${topic.title} · VisuaLab AI`
  }, [topic])

  if (error?.status === 404) return <NotFoundPage message="That topic doesn’t exist or isn’t published yet." />

  const module = topic?.visualizerKey ? getRendererModule(topic.visualizerKey) : null
  // ?step=n is 1-based, matching the "n / N" counter students see.
  const initialStep = Number.parseInt(search.get('step') ?? '', 10) - 1

  return (
    <div className="page">
      <header className="page-header">
        <div className="page-header__title">
          <button type="button" className="icon-btn drawer-btn" onClick={openDrawer} aria-label="Open topics"><MenuIcon /></button>
          <Link to={`/learn/${subjectSlug}`} className="back-link" viewTransition>
            <Chevron dir="left" size={14} strokeWidth={2.6} />{topic?.groupName ?? '…'}
          </Link>
          <h1 className="large-title topic-title">{topic?.title ?? ' '}</h1>
          <div className="page-subtitle">
            {topic?.summary ?? (topic ? topic.subjectName : ' ')}
            {topic?.isDraft && <span className="nav-badge">Draft</span>}
          </div>
        </div>
        <div className="page-header__actions">
          <Segmented label="Learning mode" options={MODES} value={presenting ? 'Present' : 'Explore'}
            onChange={(m) => setPresenting(m === 'Present')} />
          <button type="button" className="round-btn" aria-label="Full screen"
            onClick={() => document.fullscreenElement ? document.exitFullscreen() : document.documentElement.requestFullscreen?.()}>
            <MonitorIcon />
          </button>
          <AccountMenu />
        </div>
      </header>

      {error && <div className="page-body"><div className="card notice" role="alert">Couldn’t load this topic: {error.message}</div></div>}
      {!topic && !error && <div className="page-loading" aria-live="polite">Loading…</div>}

      {topic && module && (
        <VisualizerWorkspace key={key} topic={topic} module={module}
          initialStep={Number.isFinite(initialStep) ? Math.max(0, initialStep) : 0} />
      )}

      {topic && !module && (
        <div className="page-body">
          <section className="card coming-soon">
            <h2>This visualizer is being built</h2>
            <p>
              <strong>{topic.title}</strong> is part of <em>{topic.subjectName} › {topic.groupName}</em>.
              Its step-by-step animation hasn’t been added yet.
            </p>
            <p className="muted">Every visualizer is computed by a tested step generator on the server, so topics go live one at a time.</p>
          </section>
        </div>
      )}
    </div>
  )
}
