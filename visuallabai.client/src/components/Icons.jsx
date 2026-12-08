/* Line icons (SF Symbols style, tinted with --accent). Paths come from the design handoff. */

const SUBJECT_PATHS = {
  dsa: 'M4 20V14M9.3 20V8M14.6 20V11M20 20V4',
  java: 'M6 8h10v6a5 5 0 0 1-10 0zM16 9h1.5a2.5 2.5 0 0 1 0 5H16M8 2.5c0 1 1 1.5 1 2.5M11 2.5c0 1 1 1.5 1 2.5M5 21h12',
  bolt: 'M13 2L4 14h7l-1 8 9-12h-7z',
  database: 'M4 6c0-1.7 3.6-3 8-3s8 1.3 8 3-3.6 3-8 3-8-1.3-8-3zM4 6v12c0 1.7 3.6 3 8 3s8-1.3 8-3V6M4 12c0 1.7 3.6 3 8 3s8-1.3 8-3',
  globe: 'M12 3a9 9 0 1 0 0 18 9 9 0 0 0 0-18zM3 12h18M12 3c2.5 2.5 3.5 5.5 3.5 9s-1 6.5-3.5 9c-2.5-2.5-3.5-5.5-3.5-9s1-6.5 3.5-9z',
  phone: 'M8 2h8a2 2 0 0 1 2 2v16a2 2 0 0 1-2 2H8a2 2 0 0 1-2-2V4a2 2 0 0 1 2-2zM11 18.5h2',
  chip: 'M7 7h10v10H7zM9.5 9.5h5v5h-5zM10 3v4M14 3v4M10 17v4M14 17v4M3 10h4M3 14h4M17 10h4M17 14h4',
}

export function SubjectIcon({ iconKey, size = 20 }) {
  return (
    <svg width={size} height={size} viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.8"
      strokeLinecap="round" strokeLinejoin="round" aria-hidden="true" className="icon-accent">
      <path d={SUBJECT_PATHS[iconKey] ?? SUBJECT_PATHS.dsa} />
    </svg>
  )
}

export function LogoIcon() {
  return (
    <svg width="22" height="22" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2"
      strokeLinecap="round" aria-hidden="true" className="icon-accent">
      <path d={SUBJECT_PATHS.dsa} />
    </svg>
  )
}

export function Chevron({ dir = 'right', size = 10, strokeWidth = 3 }) {
  const d = { right: 'M9 6l6 6-6 6', down: 'M6 9l6 6 6-6', left: 'M15 5l-7 7 7 7', up: 'M6 15l6-6 6 6' }[dir]
  return (
    <svg width={size} height={size} viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth={strokeWidth}
      strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
      <path d={d} />
    </svg>
  )
}

export function SearchIcon() {
  return (
    <svg width="15" height="15" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2.2"
      strokeLinecap="round" aria-hidden="true">
      <circle cx="11" cy="11" r="7" /><path d="M20 20l-3.5-3.5" />
    </svg>
  )
}

export function CheckIcon({ size = 15, label }) {
  return (
    <svg width={size} height={size} viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2.6"
      strokeLinecap="round" strokeLinejoin="round" role={label ? 'img' : undefined}
      aria-label={label} aria-hidden={label ? undefined : true}>
      <path d="M5 12.5l4.5 4.5L19 7.5" />
    </svg>
  )
}

export function HalfCircleIcon({ size = 14, label }) {
  return (
    <svg width={size} height={size} viewBox="0 0 16 16" role="img" aria-label={label}>
      <circle cx="8" cy="8" r="6.5" fill="none" stroke="currentColor" strokeWidth="1.6" />
      <path d="M8 1.5a6.5 6.5 0 0 1 0 13z" fill="currentColor" />
    </svg>
  )
}

export function MonitorIcon() {
  return (
    <svg width="17" height="17" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2"
      strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
      <rect x="3" y="4" width="18" height="12" rx="2" /><path d="M12 16v4M8 20h8" />
    </svg>
  )
}

export function SidebarIcon() {
  return (
    <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.8"
      strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
      <rect x="3" y="4" width="18" height="16" rx="3" /><path d="M9 4v16" />
    </svg>
  )
}

export function MenuIcon() {
  return (
    <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2"
      strokeLinecap="round" aria-hidden="true">
      <path d="M4 7h16M4 12h16M4 17h16" />
    </svg>
  )
}

export function PersonIcon() {
  return (
    <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.8"
      strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
      <circle cx="12" cy="8" r="4" /><path d="M4 21c1.5-4 4.5-6 8-6s6.5 2 8 6" />
    </svg>
  )
}

/* ---- Playback glyphs (filled, per design) ---- */
export function FirstGlyph() {
  return (
    <svg width="17" height="17" viewBox="0 0 24 24" fill="currentColor" aria-hidden="true"><rect x="5" y="5" width="2.4" height="14" rx="1" /><path d="M19 5.6v12.8a.8.8 0 0 1-1.2.7L9 12.7a.8.8 0 0 1 0-1.4l8.8-6.4a.8.8 0 0 1 1.2.7z" /></svg>
  )
}

export function PrevGlyph() {
  return (
    <svg width="17" height="17" viewBox="0 0 24 24" fill="currentColor" aria-hidden="true"><path d="M17 5.6v12.8a.8.8 0 0 1-1.2.7L7 12.7a.8.8 0 0 1 0-1.4l8.8-6.4a.8.8 0 0 1 1.2.7z" /></svg>
  )
}

export function PlayGlyph() {
  return (
    <svg width="17" height="17" viewBox="0 0 24 24" fill="currentColor" aria-hidden="true"><path d="M8 5.6v12.8a.8.8 0 0 0 1.2.7l9.4-6.4a.8.8 0 0 0 0-1.4L9.2 4.9A.8.8 0 0 0 8 5.6z" /></svg>
  )
}

export function PauseGlyph() {
  return (
    <svg width="17" height="17" viewBox="0 0 24 24" fill="currentColor" aria-hidden="true"><rect x="6" y="5" width="4" height="14" rx="1.2" /><rect x="14" y="5" width="4" height="14" rx="1.2" /></svg>
  )
}

export function NextGlyph() {
  return (
    <svg width="17" height="17" viewBox="0 0 24 24" fill="currentColor" aria-hidden="true"><path d="M7 5.6v12.8a.8.8 0 0 0 1.2.7l8.8-6.4a.8.8 0 0 0 0-1.4L8.2 4.9A.8.8 0 0 0 7 5.6z" /></svg>
  )
}

export function LastGlyph() {
  return (
    <svg width="17" height="17" viewBox="0 0 24 24" fill="currentColor" aria-hidden="true"><path d="M5 5.6v12.8a.8.8 0 0 0 1.2.7l8.8-6.4a.8.8 0 0 0 0-1.4L6.2 4.9A.8.8 0 0 0 5 5.6z" /><rect x="16.6" y="5" width="2.4" height="14" rx="1" /></svg>
  )
}

export function SendIcon() {
  return (
    <svg width="15" height="15" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2.8"
      strokeLinecap="round" strokeLinejoin="round" aria-hidden="true"><path d="M12 19V5M5.5 11.5L12 5l6.5 6.5" /></svg>
  )
}

export function UpDownIcon() {
  return (
    <svg width="12" height="14" viewBox="0 0 12 16" fill="none" stroke="currentColor" strokeWidth="2"
      strokeLinecap="round" strokeLinejoin="round" aria-hidden="true"><path d="M3 6l3-3 3 3M3 10l3 3 3-3" /></svg>
  )
}

// Paths from the design handoff (Main.dc.html, Providers.dc.html).
function Stroke({ d, size = 15, width = 2 }) {
  return (
    <svg width={size} height={size} viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth={width}
      strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
      {(Array.isArray(d) ? d : [d]).map((p) => <path key={p} d={p} />)}
    </svg>
  )
}

export function ThumbUpIcon() {
  return <Stroke d="M7 11v9H4v-9zM7 11l4-8a2 2 0 0 1 2 2v4h5.5a2 2 0 0 1 2 2.3l-1.2 7A2 2 0 0 1 17.3 20H7" />
}

export function ThumbDownIcon() {
  return <Stroke d="M17 13V4h3v9zM17 13l-4 8a2 2 0 0 1-2-2v-4H5.5a2 2 0 0 1-2-2.3l1.2-7A2 2 0 0 1 6.7 4H17" />
}

export function ShieldCheckIcon() {
  return <Stroke size={20} width={1.8} d={['M12 3l7 3v5c0 4.5-3 8.3-7 10-4-1.7-7-5.5-7-10V6z', 'M9 12l2 2 4-4']} />
}

export function PlusCircleIcon() {
  return <Stroke size={18} width={1.8} d={['M12 21a9 9 0 1 0 0-18 9 9 0 0 0 0 18z', 'M12 8v8M8 12h8']} />
}

export function ArrowUpIcon() {
  return <Stroke size={14} width={2.4} d="M6 15l6-6 6 6" />
}

export function ArrowDownIcon() {
  return <Stroke size={14} width={2.4} d="M6 9l6 6 6-6" />
}
