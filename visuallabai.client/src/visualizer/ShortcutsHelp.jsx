const KEYS = [
  ['Space', 'Play / pause'],
  ['← →', 'Previous / next step'],
  ['Home End', 'First / last step'],
  ['R', 'Reset'],
  ['+ −', 'Faster / slower'],
  ['F', 'Full screen'],
  ['?', 'Show or hide this list'],
]

/** Keyboard shortcuts popover (FR-VIS-14). */
export default function ShortcutsHelp({ onClose }) {
  return (
    <div className="shortcuts glass" role="dialog" aria-label="Keyboard shortcuts">
      <div className="shortcuts__head">
        <span>Keyboard shortcuts</span>
        <button type="button" className="link-btn" onClick={onClose}>Done</button>
      </div>
      <dl>
        {KEYS.map(([k, d]) => (
          <div key={k}><dt>{k.split(' ').map((x) => <kbd key={x}>{x}</kbd>)}</dt><dd>{d}</dd></div>
        ))}
      </dl>
    </div>
  )
}
