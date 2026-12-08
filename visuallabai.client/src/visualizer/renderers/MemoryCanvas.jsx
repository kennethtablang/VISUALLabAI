import { OpLine, Output } from './CellsCanvas.jsx'

/**
 * An array as a block of memory: one slot per element with its byte address above and its index below.
 * State: { cells[], length, baseAddress, elementSize, marks{index: kind}, formula, output[], currentOp }.
 * Slots at or past `length` are allocated but unused.
 */
export default function MemoryCanvas({ step }) {
  const s = step.state
  return (
    <div className="mem-view" style={{ '--cap': s.cells.length }}>
      <OpLine op={s.currentOp} />
      <div className={`mem-formula${s.formula ? '' : ' is-empty'}`} aria-live="polite">
        {s.formula ? <><span className="mem-formula__label">address =</span> <code>{s.formula}</code></> : 'address = base + index × size'}
      </div>
      <div className="mem-block" role="img"
        aria-label={`Array of capacity ${s.cells.length}, length ${s.length}: ${s.cells.slice(0, s.length).join(', ') || 'empty'}`}>
        {s.cells.map((v, i) => {
          const used = i < s.length
          return (
            <div key={i} className="mem-col">
              <div className="mem-addr">{s.baseAddress + i * s.elementSize}</div>
              <div className="mem-cell" data-state={s.marks?.[i] ?? (used ? 'filled' : 'unused')}>{v ?? ''}</div>
              <div className="mem-idx">[{i}]</div>
            </div>
          )
        })}
      </div>
      <div className="mem-legend">
        <span>length <b>{s.length}</b></span>
        <span>capacity <b>{s.cells.length}</b></span>
        <span>{s.elementSize} bytes per int</span>
      </div>
      <Output items={s.output} />
    </div>
  )
}
