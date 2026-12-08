import { Link, NavLink, Outlet } from 'react-router'
import { Chevron } from '../../components/Icons.jsx'

// Icon paths from the design handoff (Providers.dc.html).
const ICONS = {
  gear: 'M12 15a3 3 0 1 0 0-6 3 3 0 0 0 0 6zM19.4 15a1.7 1.7 0 0 0 .3 1.8l.1.1a2 2 0 1 1-2.8 2.8l-.1-.1a1.7 1.7 0 0 0-1.8-.3 1.7 1.7 0 0 0-1 1.5V21a2 2 0 1 1-4 0v-.1a1.7 1.7 0 0 0-1.1-1.5 1.7 1.7 0 0 0-1.8.3l-.1.1a2 2 0 1 1-2.8-2.8l.1-.1a1.7 1.7 0 0 0 .3-1.8 1.7 1.7 0 0 0-1.5-1H3a2 2 0 1 1 0-4h.1a1.7 1.7 0 0 0 1.5-1.1 1.7 1.7 0 0 0-.3-1.8l-.1-.1a2 2 0 1 1 2.8-2.8l.1.1a1.7 1.7 0 0 0 1.8.3H9a1.7 1.7 0 0 0 1-1.5V3a2 2 0 1 1 4 0v.1a1.7 1.7 0 0 0 1 1.5 1.7 1.7 0 0 0 1.8-.3l.1-.1a2 2 0 1 1 2.8 2.8l-.1.1a1.7 1.7 0 0 0-.3 1.8V9a1.7 1.7 0 0 0 1.5 1H21a2 2 0 1 1 0 4h-.1a1.7 1.7 0 0 0-1.5 1z',
  book: 'M4 5a2 2 0 0 1 2-2h13v16H6a2 2 0 0 0-2 2zM4 21V5M8 7h7',
  people: 'M16 20v-1.5a3.5 3.5 0 0 0-3.5-3.5h-5A3.5 3.5 0 0 0 4 18.5V20M10 11a3.5 3.5 0 1 0 0-7 3.5 3.5 0 0 0 0 7zM20 20v-1.5a3.5 3.5 0 0 0-2.5-3.3M15.5 4.2a3.5 3.5 0 0 1 0 6.6',
  chip: 'M7 7h10v10H7zM10 3v4M14 3v4M10 17v4M14 17v4M3 10h4M3 14h4M17 10h4M17 14h4',
  doc: 'M14 3H7a2 2 0 0 0-2 2v14a2 2 0 0 0 2 2h10a2 2 0 0 0 2-2V8zM14 3v5h5M9 13h6M9 17h4',
  chart: 'M4 20V10M10 20V4M16 20v-7M22 20H2',
}

const NAV = [
  { label: 'General', icon: 'gear' },
  { label: 'Subjects & Topics', icon: 'book' },
  { label: 'Users & Sections', icon: 'people', to: '/settings/users' },
  { label: 'AI Providers', icon: 'chip', to: '/settings/ai' },
  { label: 'Prompt Templates', icon: 'doc' },
  { label: 'Usage & Logs', icon: 'chart' },
]

function NavIcon({ name }) {
  return (
    <svg width="19" height="19" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.8"
      strokeLinecap="round" strokeLinejoin="round" aria-hidden="true"><path d={ICONS[name]} /></svg>
  )
}

/** Administrator settings shell (design: settings-ai-providers.png). Pages not built yet are listed as "Soon". */
export default function SettingsLayout() {
  return (
    <div className="wallpaper">
      <div className="app-window">
        <nav aria-label="Settings" className="sidebar settings-nav glass">
          <Link to="/" className="back-link settings-nav__back"><Chevron dir="left" size={14} strokeWidth={2.6} />Visualizer</Link>
          <div className="settings-nav__title">Settings</div>
          {NAV.map((n) => n.to ? (
            <NavLink key={n.label} to={n.to} className={({ isActive }) => `settings-nav__item t${isActive ? ' is-active' : ''}`}>
              <NavIcon name={n.icon} />{n.label}
            </NavLink>
          ) : (
            <span key={n.label} className="settings-nav__item is-disabled" aria-disabled="true">
              <NavIcon name={n.icon} />{n.label}<span className="settings-nav__soon">Soon</span>
            </span>
          ))}
        </nav>
        <div className="content settings-content">
          <Outlet />
        </div>
      </div>
    </div>
  )
}
