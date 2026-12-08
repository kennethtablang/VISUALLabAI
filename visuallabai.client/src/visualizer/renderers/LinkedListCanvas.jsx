import { Fragment } from 'react'
import { OpLine, Output } from './CellsCanvas.jsx'

/**
 * Singly linked list: head → [value|•] → … → null.
 * State: { nodes[{id, value}], pointers{name: position}, marks{position: kind}, detached, detachedAt, detachedNext,
 *          removed, output[], currentOp }.
 * The list is a grid: column 1 "head", column 2 its arrow, node i in column 3 + 2i, its arrow in 4 + 2i, then null.
 * A new node waits in the lane above the arrow it will replace; an unlinked node drops into the lane below.
 */
export default function LinkedListCanvas({ step }) {
  const s = step.state
  const n = s.nodes.length
  const nodeCol = (i) => 3 + 2 * i
  const columns = ['auto', 'var(--ll-arrow)', ...s.nodes.flatMap(() => ['var(--ll-node)', 'var(--ll-arrow)']), 'auto'].join(' ')
  const labels = {}
  for (const [name, pos] of Object.entries(s.pointers ?? {})) {
    if (pos >= 0 && pos < n) labels[pos] = labels[pos] ? `${labels[pos]}, ${name}` : name
  }
  const nextText = s.detached
    ? (s.detachedNext == null ? 'next → null' : `next → ${s.nodes[s.detachedNext]?.value}`)
    : null

  return (
    <div className="ll-view">
      <OpLine op={s.currentOp} />
      <div className="ll-scroll">
        <div className="ll-grid" style={{ gridTemplateColumns: columns }}
          role="img" aria-label={`List: ${n ? s.nodes.map((x) => x.value).join(' → ') + ' → null' : 'empty (head is null)'}`}>
          {/* Lane above: the new node, over the gap it will go into. */}
          <div className="ll-lane" style={{ gridColumn: `1 / -1`, gridRow: 1 }} />
          {s.detached && (
            <div className="ll-detached" style={{ gridColumn: 2 + 2 * (s.detachedAt ?? 0), gridRow: 1 }}>
              <Node value={s.detached.value} state="new" />
              <span className="ll-detached__next">{nextText}</span>
            </div>
          )}

          {/* The list itself. */}
          <div className="ll-head" style={{ gridColumn: 1, gridRow: 2 }}>head</div>
          <Arrow col={2} />
          {s.nodes.map((node, i) => (
            <Fragment key={node.id}>
              <div style={{ gridColumn: nodeCol(i), gridRow: 2 }} className="ll-cell">
                <Node value={node.value} state={s.marks?.[i]} />
              </div>
              <Arrow col={nodeCol(i) + 1} />
              <div className="ll-ptr" style={{ gridColumn: nodeCol(i), gridRow: 3 }}>{labels[i] ?? ''}</div>
              <div className="ll-idx" style={{ gridColumn: nodeCol(i), gridRow: 4 }}>{i}</div>
            </Fragment>
          ))}
          <div className="ll-null" style={{ gridColumn: 3 + 2 * n, gridRow: 2 }}>null</div>
        </div>
      </div>
      {s.removed && (
        <div className="ll-removed" key={s.removed.id}>
          <span className="ll-removed__label">Unlinked</span>
          <Node value={s.removed.value} state="removed" />
        </div>
      )}
      <Output items={s.output} />
    </div>
  )
}

function Node({ value, state }) {
  return (
    <div className="ll-node" data-state={state ?? 'idle'}>
      <span className="ll-node__val">{value}</span>
      <span className="ll-node__next" aria-hidden="true">•</span>
    </div>
  )
}

function Arrow({ col }) {
  return <div className="ll-arrow" style={{ gridColumn: col, gridRow: 2 }} aria-hidden="true" />
}
