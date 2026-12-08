import { useOutletContext } from 'react-router'
import { useElementSize } from '../../lib/useElementSize.js'

/**
 * Graph search (BFS / DFS). Layout: layers by distance from the start node (ignoring direction),
 * nodes in each layer in the order a breadth-first sweep meets them; unreachable nodes form a last layer.
 * State: { nodes[], edges[[a,b]], directed, start, nodeMarks{label: kind}, edgeMarks{"a-b": kind}, notes{label: text},
 *          aux[], auxLabel, visit[] }.
 */
export default function GraphCanvas({ step }) {
  const s = step.state
  const [areaRef, size] = useElementSize()
  const pos = layoutGraph(s.nodes, s.edges, s.start)
  const queue = s.auxLabel === 'Queue'
  // Edges are drawn in pixels so arrowheads keep their shape and stop at the node's rim.
  const px = (p) => ({ x: (p.x / 100) * size.width, y: (p.y / 100) * size.height })
  // Presentation Mode (FR-MODE-05) draws bigger nodes for projectors.
  const presenting = useOutletContext()?.presenting ?? false
  const radius = presenting
    ? Math.min(36, Math.max(22, Math.min(size.width * 0.045, size.height * 0.09)))
    : Math.min(26, Math.max(17, Math.min(size.width * 0.035, size.height * 0.07)))

  return (
    <div className="graph-view">
      <div className="graph-area" ref={areaRef} style={{ '--gn': `${radius * 2}px` }} role="img"
        aria-label={`${s.directed ? 'Directed' : 'Undirected'} graph with ${s.nodes.length} nodes and ${s.edges.length} edges; search starts at ${s.start}.`}>
        {size.width > 0 && (
          <svg className="graph-edges" width={size.width} height={size.height} aria-hidden="true">
            {s.edges.map(([a, b]) => {
              const key = `${a}-${b}`
              const mark = s.edgeMarks?.[key]
              const from = px(pos[a])
              const to = px(pos[b])
              const dx = to.x - from.x
              const dy = to.y - from.y
              const len = Math.hypot(dx, dy) || 1
              const ux = dx / len
              const uy = dy / len
              const end = s.directed ? radius + 2 : 0
              const x2 = to.x - ux * end
              const y2 = to.y - uy * end
              return (
                <g key={key} className={`graph-edge${mark ? ` is-${mark}` : ''}`}>
                  <line x1={from.x} y1={from.y} x2={s.directed ? x2 - ux * 8 : x2} y2={s.directed ? y2 - uy * 8 : y2} />
                  {s.directed && (
                    <polygon points={`${x2},${y2} ${x2 - ux * 11 - uy * 5.5},${y2 - uy * 11 + ux * 5.5} ${x2 - ux * 11 + uy * 5.5},${y2 - uy * 11 - ux * 5.5}`} />
                  )}
                </g>
              )
            })}
          </svg>
        )}
        {s.nodes.map((n) => (
          <div key={n} className="graph-node-wrap" style={{ left: `${pos[n].x}%`, top: `${pos[n].y}%` }}>
            <div className="graph-node" data-state={s.nodeMarks?.[n] ?? 'idle'}>
              {n}
              {n === s.start && <span className="graph-node__start">start</span>}
            </div>
            {s.notes?.[n] && <div className="graph-note">{s.notes[n]}</div>}
          </div>
        ))}
      </div>
      <div className="tree-strip">
        <span className="tree-strip__label">{queue ? 'Queue (front →)' : 'Call stack (top →)'}</span>
        {s.aux.length === 0 && <span className="tree-strip__empty">empty</span>}
        {s.aux.map((v, i) => <span key={`${i}-${v}`} className="tree-strip__item">{v}</span>)}
      </div>
      <div className="tree-strip tree-strip--visit">
        <span className="tree-strip__label">Visited</span>
        {s.visit.length === 0 && <span className="tree-strip__empty">nothing yet</span>}
        {s.visit.map((v) => <span key={v} className="tree-strip__item">{v}</span>)}
      </div>
    </div>
  )
}

function layoutGraph(nodes, edges, start) {
  const adj = new Map(nodes.map((n) => [n, []]))
  for (const [a, b] of edges) { adj.get(a).push(b); adj.get(b).push(a) }
  for (const list of adj.values()) list.sort()
  const layer = { [start]: 0 }
  const layers = [[start]]
  const q = [start]
  while (q.length) {
    const u = q.shift()
    for (const v of adj.get(u)) {
      if (layer[v] != null) continue
      layer[v] = layer[u] + 1
      ;(layers[layer[v]] ??= []).push(v)
      q.push(v)
    }
  }
  const rest = nodes.filter((n) => layer[n] == null)
  if (rest.length) layers.push(rest)
  const pos = {}
  layers.forEach((row, d) => {
    row.forEach((n, i) => {
      // Stagger alternate layers slightly so straight vertical overlaps are rarer.
      const shift = row.length > 1 ? 0 : (d % 2 ? 6 : -6) * (d > 0 ? 1 : 0)
      pos[n] = {
        x: Math.min(94, Math.max(6, ((i + 0.5) / row.length) * 100 + shift)),
        y: layers.length <= 1 ? 50 : 10 + (d / (layers.length - 1)) * 80,
      }
    })
  })
  return pos
}
