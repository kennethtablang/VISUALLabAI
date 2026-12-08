/**
 * Bars for array algorithms (design handoff §4).
 *
 * Two state shapes are drawn:
 *  - Bubble Sort: { array, sortedFrom } with j / j+1 taken from the step's targets;
 *  - the other array topics: { array, sorted[], pointers{label: index}, marks{index: kind}, range?, key? }.
 * Marks: min / pivot (indigo), hole (dashed outline of the key's free slot), visited (faded), found (green ring),
 * written (light green: merged so far). Merge sort also sends `halves` {left, right, i, j}, drawn above the bars.
 * compare → blue + lift; swap/shift → orange + columns slide; sorted → green.
 * Pointer labels and a ✓ under sorted bars mean color is never the only cue (NFR-USE-03).
 */
export default function BarArrayCanvas({ step }) {
  const s = step.state
  const { array } = s
  const max = Math.max(...array, s.key ?? 0, 1)
  const pairAction = step.action === 'compare' || step.action === 'swap'
  const [a, b] = step.targets ?? []
  const legacy = s.sortedFrom !== undefined
  const sorted = legacy ? null : new Set(s.sorted ?? [])
  const marks = s.marks ?? {}
  const range = s.range ?? null

  // Pointer labels per index (bubble sort: j / j+1 from targets).
  const labels = {}
  if (legacy) {
    if (pairAction) { labels[a] = 'j'; labels[b] = 'j+1' }
  } else {
    for (const [name, idx] of Object.entries(s.pointers ?? {})) {
      if (idx >= 0 && idx < array.length) labels[idx] = labels[idx] ? `${labels[idx]} ${name}` : name
    }
  }

  const moving = step.action === 'swap' || step.action === 'shift'
  const writing = step.action === 'write' || step.action === 'copyRest' || step.action === 'place'
  const targets = new Set(step.targets ?? [])

  const keyLabel = step.variables?.target !== undefined ? 'Target' : 'Key'

  return (
    <div className="array-view">
      {s.halves && <Halves halves={s.halves} />}
      {s.key != null && (
        <div className="key-chip" aria-label={`${keyLabel} ${s.key}`}>{keyLabel} <b>{s.key}</b></div>
      )}
      <div className="bars" style={{ '--n': array.length }} role="img" aria-label={`Array: ${array.join(', ')}`}>
        {array.map((v, idx) => {
          const mark = marks[idx]
          const isSorted = legacy ? idx >= s.sortedFrom : sorted.has(idx)
          const outside = range && (range.length === 0 || idx < range[0] || idx > range[1])

          let kind = 'idle'
          if (mark === 'found') kind = 'found'
          else if (mark === 'hole') kind = 'hole'
          else if (legacy && pairAction && (idx === a || idx === b)) kind = step.action
          else if (!legacy && targets.has(idx) && (step.action === 'compare' || step.action === 'mid')) kind = 'compare'
          else if (!legacy && targets.has(idx) && (moving || writing)) kind = 'swap'
          else if (mark === 'min' || mark === 'pivot') kind = 'min'
          else if (isSorted) kind = 'sorted'
          else if (mark === 'visited') kind = 'visited'
          else if (mark === 'written') kind = 'written'

          // Swapped/shifted columns slide in from their old slot. A fresh key restarts the animation.
          let slide = ''
          if (moving && targets.has(idx) && targets.size === 2) {
            const lo = Math.min(...targets)
            slide = idx === lo ? ' swap-from-right' : ' swap-from-left'
            if (step.action === 'shift' && idx === lo) slide = ''   // the source keeps its copy until the hole moves
          }
          const key = slide ? `${idx}@${step.index}` : idx
          const shown = kind === 'hole' ? s.key ?? v : v
          const ptr = labels[idx] ?? (kind === 'sorted' ? '✓' : kind === 'found' ? '✓' : '')

          return (
            <div key={key} className={`bar-col${slide}${outside ? ' is-out' : ''}`}>
              <div className="bar" data-state={kind} style={{ '--v': (shown / max).toFixed(3) }}
                aria-label={kind === 'hole' ? `free slot for key ${s.key}` : undefined}>
                {kind === 'hole' ? '' : v}
              </div>
              <div className="bar-idx">{idx}</div>
              <div className={`bar-ptr${kind === 'sorted' || kind === 'found' ? ' is-sorted' : ''}`}>{ptr}</div>
            </div>
          )
        })}
      </div>
    </div>
  )
}

/** Merge sort's two sorted halves; the next value to take from each is highlighted, taken ones fade. */
function Halves({ halves }) {
  const row = (name, values, next) => (
    <div className="halves__row" aria-label={`${name} half: ${values.join(', ')}`}>
      <span className="halves__name">{name}</span>
      {values.map((v, i) => (
        <span key={i} className={`halves__cell${i < next ? ' is-taken' : i === next ? ' is-next' : ''}`}>{v}</span>
      ))}
    </div>
  )
  return (
    <div className="halves">
      {row('L', halves.left, halves.i)}
      {row('R', halves.right, halves.j)}
    </div>
  )
}
