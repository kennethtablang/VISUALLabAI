import BarArrayCanvas from './BarArrayCanvas.jsx'

/**
 * Heap sort: the heap part of the array (indices below `variables.heapSize`) drawn as a binary tree,
 * above the usual bars. Index i sits at level ⌊log₂(i + 1)⌋; its children are 2i + 1 and 2i + 2.
 */
export default function HeapCanvas({ step, prevStep }) {
  const s = step.state
  const size = step.variables?.heapSize ?? s.array.length
  const targets = new Set(step.targets ?? [])
  const levels = size > 0 ? Math.floor(Math.log2(size)) + 1 : 1
  const pos = (i) => {
    const d = Math.floor(Math.log2(i + 1))
    const p = i - (2 ** d - 1)
    return { x: ((p + 0.5) / 2 ** d) * 100, y: levels <= 1 ? 50 : 10 + (d / (levels - 1)) * 80 }
  }
  const kindOf = (i) => {
    if (targets.has(i) && step.action === 'compare') return 'active'
    if (targets.has(i) && step.action === 'swap') return 'swapping'
    if (s.marks?.[i] === 'min') return 'found'
    return 'idle'
  }
  const nodes = Array.from({ length: size }, (_, i) => i)

  return (
    <div className="heap-view">
      <div className="heap-tree" style={{ '--levels': levels }} role="img"
        aria-label={size ? `Heap of ${size}: ${s.array.slice(0, size).join(', ')}` : 'The heap is empty'}>
        {size === 0 && <div className="tree-empty">Heap is empty: every value is in place</div>}
        <svg className="tree-edges" viewBox="0 0 100 100" preserveAspectRatio="none" aria-hidden="true">
          {nodes.filter((i) => i > 0).map((i) => {
            const a = pos(Math.floor((i - 1) / 2))
            const b = pos(i)
            return <line key={i} x1={a.x} y1={a.y} x2={b.x} y2={b.y} vectorEffect="non-scaling-stroke" />
          })}
        </svg>
        {nodes.map((i) => {
          const p = pos(i)
          return (
            <div key={i} className="tree-node-wrap" style={{ left: `${p.x}%`, top: `${p.y}%` }}>
              <div className="tree-node" data-state={kindOf(i)}>{s.array[i]}</div>
              <div className="tree-ptr heap-idx">[{i}]</div>
            </div>
          )
        })}
      </div>
      <div className="heap-bars">
        <BarArrayCanvas step={step} prevStep={prevStep} />
      </div>
    </div>
  )
}
