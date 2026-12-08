import { OpLine, Output } from './CellsCanvas.jsx'

const TRAIL = new Set(['active', 'path', 'found', 'succ', 'removing', 'onStack'])

/**
 * Binary tree: x = in-order position, y = depth, so a search tree never overlaps itself.
 * State: { nodes[{id, value, left, right}], root, marks{id: kind}, pointers{name: id}, pending, aux[], auxLabel,
 *          visit[], output[], currentOp }.
 * Nodes are keyed by id and positioned with left/top percentages, so they slide when the tree changes shape.
 */
export default function TreeCanvas({ step }) {
  const s = step.state
  const layout = layoutTree(s.nodes, s.root)
  const marks = s.marks ?? {}
  const labels = {}
  for (const [name, id] of Object.entries(s.pointers ?? {})) labels[id] = labels[id] ? `${labels[id]}, ${name}` : name
  const pendingAt = s.pending != null ? (s.pointers?.cur ?? s.pointers?.node) : null

  return (
    <div className="tree-view">
      <OpLine op={s.currentOp} incoming={pendingAt == null ? s.pending : null} />
      <div className="tree-area" style={{ '--levels': Math.max(layout.levels, 1) }}
        role="img" aria-label={describe(s, layout)}>
        {s.root == null && <div className="tree-empty">Empty tree (root is null)</div>}
        <svg className="tree-edges" viewBox="0 0 100 100" preserveAspectRatio="none" aria-hidden="true">
          {layout.edges.map(([from, to]) => {
            const a = layout.pos[from]
            const b = layout.pos[to]
            const hot = TRAIL.has(marks[from]) && TRAIL.has(marks[to])
            return <line key={`${from}-${to}`} x1={a.x} y1={a.y} x2={b.x} y2={b.y} className={hot ? 'is-hot' : undefined}
              vectorEffect="non-scaling-stroke" />
          })}
        </svg>
        {s.nodes.map((n) => {
          const p = layout.pos[n.id]
          return (
            <div key={n.id} className="tree-node-wrap" style={{ left: `${p.x}%`, top: `${p.y}%` }}>
              <div className="tree-node" data-state={marks[n.id] ?? 'idle'}>{n.value}</div>
              {labels[n.id] && <div className="tree-ptr">{labels[n.id]}</div>}
              {pendingAt === n.id && <div className="tree-pending" key={`p-${s.pending}`}>{s.pending}</div>}
            </div>
          )
        })}
      </div>
      {s.auxLabel && <Strip label={s.auxLabel === 'Queue' ? 'Queue (front →)' : 'Call stack (top →)'}
        items={s.aux} kind={s.auxLabel === 'Queue' ? 'queue' : 'stack'} empty="empty" />}
      {s.auxLabel && <Strip label="Visited" items={s.visit} kind="visit" empty="nothing yet" />}
      <Output items={s.output} />
    </div>
  )
}

function Strip({ label, items, kind, empty }) {
  return (
    <div className={`tree-strip tree-strip--${kind}`}>
      <span className="tree-strip__label">{label}</span>
      {items.length === 0 && <span className="tree-strip__empty">{empty}</span>}
      {items.map((v, i) => <span key={`${i}-${v}`} className="tree-strip__item">{v}</span>)}
    </div>
  )
}

/** In-order index → x (percent), depth → y (percent). */
function layoutTree(nodes, root) {
  const byId = new Map(nodes.map((n) => [n.id, n]))
  const order = []
  const depth = {}
  const edges = []
  let levels = 0
  const walk = (id, d) => {
    if (id == null || !byId.has(id)) return
    const n = byId.get(id)
    depth[id] = d
    levels = Math.max(levels, d + 1)
    if (n.left != null) { edges.push([id, n.left]); walk(n.left, d + 1) }
    order.push(id)
    if (n.right != null) { edges.push([id, n.right]); walk(n.right, d + 1) }
  }
  walk(root, 0)
  const pos = {}
  const count = Math.max(order.length, 1)
  order.forEach((id, i) => {
    pos[id] = {
      x: ((i + 0.5) / count) * 100,
      y: levels <= 1 ? 50 : 8 + (depth[id] / (levels - 1)) * 84,
    }
  })
  return { pos, edges, levels }
}

function describe(s, layout) {
  if (s.root == null) return 'Empty tree'
  const byId = new Map(s.nodes.map((n) => [n.id, n]))
  const root = byId.get(s.root)
  return `Binary tree with ${s.nodes.length} nodes and ${layout.levels} levels, root ${root?.value}.`
}
