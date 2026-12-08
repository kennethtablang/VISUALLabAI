/**
 * Array cells for the stack (vertical, top at the top) and circular queue (horizontal).
 * State: { layout, cells[], pointers{name: index}, marks{index: kind}, incoming, outgoing, output[], currentOp }.
 * Marks: active (blue), new (green), error (red). Empty slots are dashed.
 */
export default function CellsCanvas({ step }) {
  const s = step.state
  const stack = s.layout === 'stack'
  const labels = {}
  for (const [name, idx] of Object.entries(s.pointers ?? {})) labels[idx] = labels[idx] ? `${labels[idx]}, ${name}` : name

  return (
    <div className={`cells-view cells-view--${s.layout}`} style={{ '--cap': s.cells.length }}>
      <OpLine op={s.currentOp} incoming={s.incoming} outgoing={s.outgoing} stack={stack} />
      <div className="cells" role="img"
        aria-label={`${stack ? 'Stack' : 'Queue'} slots: ${s.cells.map((v) => v ?? 'empty').join(', ')}`}>
        {s.cells.map((v, i) => {
          const kind = s.marks?.[i] ?? (v == null ? 'empty' : 'filled')
          return (
            <div key={i} className="cell-col">
              <div className="cell-idx">{i}</div>
              <div className="cell" data-state={kind}>{v ?? ''}</div>
              <div className="cell-ptr">{labels[i] ?? ''}</div>
            </div>
          )
        })}
      </div>
      {!stack && <div className="cells-hint">Slots are reused in a circle: after slot {s.cells.length - 1} comes slot 0.</div>}
      <Output items={s.output} />
    </div>
  )
}

export function OpLine({ op, incoming, outgoing, stack }) {
  if (!op && incoming == null && outgoing == null) return <div className="op-line" />
  return (
    <div className="op-line">
      {op && <span className="op-chip"><span className="op-chip__label">Running</span> <code>{op}</code></span>}
      {incoming != null && <span className="xfer xfer--in">{stack ? '↓' : '→'} {incoming}</span>}
      {outgoing != null && <span key={`out-${outgoing}`} className="xfer xfer--out">{outgoing} {stack ? '↑' : '←'} out</span>}
    </div>
  )
}

export function Output({ items }) {
  if (!items?.length) return null
  return (
    <div className="op-output" aria-label="Returned values">
      <span className="op-output__label">Returned</span>
      {items.map((v, i) => (
        <span key={i} className={`op-output__item${/overflow|underflow|error|not found/.test(v) ? ' is-bad' : ''}`}>{v}</span>
      ))}
    </div>
  )
}
