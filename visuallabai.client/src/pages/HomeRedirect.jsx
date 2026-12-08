import { Navigate, useOutletContext } from 'react-router'

/** "/" opens the first topic that has a working visualizer. */
export default function HomeRedirect() {
  const { tree } = useOutletContext()
  if (!tree) return <div className="page-loading" aria-live="polite">Loading…</div>

  for (const s of tree.subjects)
    for (const g of s.groups)
      for (const t of g.topics)
        if (t.hasVisualizer) return <Navigate to={`/learn/${s.slug}/${t.slug}`} replace />

  const first = tree.subjects[0]
  return first ? <Navigate to={`/learn/${first.slug}`} replace /> : <div className="page-loading">No subjects yet.</div>
}
