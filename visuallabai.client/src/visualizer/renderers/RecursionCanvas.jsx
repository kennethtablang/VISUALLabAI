/**
 * Recursion: the call stack (top frame first) beside either the tree of calls (factorial, Fibonacci)
 * or the pegs (Towers of Hanoi).
 * State: { function, stack[{id, call, note, status}], calls[{id, parent, call, result, status}], pegs?, output[] }.
 */
export default function RecursionCanvas({ step }) {
  const s = step.state
  const hanoi = s.function === 'hanoi'
  return (
    <div className="rec-view">
      <section className="rec-stack" aria-label="Call stack">
        <h3 className="rec-title">Call stack <span>(top first)</span></h3>
        {s.stack.length === 0 && <div className="rec-empty">empty</div>}
        <ol className="rec-frames">
          {[...s.stack].reverse().map((f) => (
            <li key={f.id} className="rec-frame" data-state={f.status}>
              <code className="rec-frame__call">{f.call}</code>
              {f.note && <span className="rec-frame__note">{f.note}</span>}
            </li>
          ))}
        </ol>
      </section>
      <section className="rec-side" aria-label={hanoi ? 'Pegs' : 'Tree of calls'}>
        <h3 className="rec-title">{hanoi ? 'Pegs' : 'Tree of calls'}</h3>
        {hanoi ? <Pegs pegs={s.pegs} /> : <CallTree calls={s.calls} />}
        {hanoi && s.output.length > 0 && (
          <div className="rec-moves">Moves: {s.output.map((m, i) => <code key={i}>{m}</code>)}</div>
        )}
        {!hanoi && s.output.length > 0 && <div className="rec-result">{s.output[0]}</div>}
      </section>
    </div>
  )
}

function Pegs({ pegs }) {
  const total = pegs.reduce((n, p) => n + p.length, 0)
  return (
    <div className="pegs" style={{ '--discs': Math.max(total, 1) }}>
      {pegs.map((discs, i) => (
        <div key={i} className="peg">
          <div className="peg__rod" />
          <div className="peg__discs">
            {discs.map((d) => (
              <div key={d} className="disc" style={{ '--size': d / Math.max(total, 1) }}>{d}</div>
            ))}
          </div>
          <div className="peg__base" />
          <div className="peg__label">{'ABC'[i]}</div>
        </div>
      ))}
    </div>
  )
}

/** Leaves get consecutive x positions; a parent sits over the middle of its children. */
function CallTree({ calls }) {
  if (calls.length === 0) return <div className="rec-empty">No calls yet</div>
  const children = new Map(calls.map((c) => [c.id, []]))
  let root = null
  for (const c of calls) {
    if (c.parent == null) root = c.id
    else children.get(c.parent)?.push(c.id)
  }
  const pos = {}
  let leaf = 0
  let levels = 0
  const place = (id, d) => {
    levels = Math.max(levels, d + 1)
    const kids = children.get(id)
    if (kids.length === 0) pos[id] = { x: leaf++, d }
    else {
      kids.forEach((k) => place(k, d + 1))
      pos[id] = { x: (pos[kids[0]].x + pos[kids[kids.length - 1]].x) / 2, d }
    }
  }
  place(root, 0)
  const X = (id) => ((pos[id].x + 0.5) / Math.max(leaf, 1)) * 100
  const Y = (id) => (levels <= 1 ? 50 : 6 + (pos[id].d / (levels - 1)) * 82)
  const byId = new Map(calls.map((c) => [c.id, c]))

  return (
    <div className="call-tree" style={{ '--leaves': leaf }}>
      <svg className="tree-edges" viewBox="0 0 100 100" preserveAspectRatio="none" aria-hidden="true">
        {calls.filter((c) => c.parent != null).map((c) => (
          <line key={c.id} x1={X(c.parent)} y1={Y(c.parent)} x2={X(c.id)} y2={Y(c.id)} vectorEffect="non-scaling-stroke"
            className={byId.get(c.parent).status !== 'done' && c.status !== 'done' ? 'is-hot' : undefined} />
        ))}
      </svg>
      {calls.map((c) => (
        <div key={c.id} className="call-node-wrap" style={{ left: `${X(c.id)}%`, top: `${Y(c.id)}%` }}>
          <div className="call-node" data-state={c.status}>
            <span>{c.call}</span>
            {c.result != null && <b>= {c.result}</b>}
          </div>
        </div>
      ))}
    </div>
  )
}
