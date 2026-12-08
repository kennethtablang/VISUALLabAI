import { useCallback, useEffect, useState } from 'react'
import { Outlet } from 'react-router'
import { api, isAbort } from '../api/client.js'
import { useAuth } from '../auth/AuthContext.js'
import { useLocalStorage } from '../lib/useLocalStorage.js'
import Sidebar from './Sidebar.jsx'

/** Wallpaper + app window + sidebar slot (design handoff §3.1). */
export default function AppShell() {
  const [tree, setTree] = useState(null)
  const [treeError, setTreeError] = useState(null)
  const [reload, setReload] = useState(0)
  const [presenting, setPresenting] = useState(false)
  const [drawerOpen, setDrawerOpen] = useState(false)
  const [rail, setRail] = useLocalStorage('vl.sidebar.rail', false)
  const { user, ready } = useAuth()
  const userKey = ready ? (user?.id ?? 'guest') : null

  // Reload when the signed-in user changes: Instructors and Administrators also see draft topics.
  useEffect(() => {
    if (userKey === null) return
    const ctrl = new AbortController()
    api.navTree(ctrl.signal)
      .then((t) => { setTree(t); setTreeError(null) })
      .catch((e) => { if (!isAbort(e)) setTreeError(e) })
    return () => ctrl.abort()
  }, [reload, userKey])

  // Esc leaves Presentation Mode.
  useEffect(() => {
    if (!presenting) return
    const onKey = (e) => { if (e.key === 'Escape') setPresenting(false) }
    window.addEventListener('keydown', onKey)
    return () => window.removeEventListener('keydown', onKey)
  }, [presenting])

  const closeDrawer = useCallback(() => setDrawerOpen(false), [])
  const openDrawer = useCallback(() => setDrawerOpen(true), [])

  const windowClass = ['app-window', presenting && 'is-presenting', rail && 'has-rail', drawerOpen && 'drawer-open']
    .filter(Boolean).join(' ')

  return (
    <div className="wallpaper">
      <div className={windowClass}>
        <Sidebar tree={tree} error={treeError} onRetry={() => setReload((n) => n + 1)}
          rail={rail} onToggleRail={() => setRail((r) => !r)} onNavigate={closeDrawer} />
        <div className="drawer-scrim" onClick={closeDrawer} aria-hidden="true" />
        <div className="content">
          <Outlet context={{ tree, presenting, setPresenting, openDrawer }} />
        </div>
      </div>
    </div>
  )
}
