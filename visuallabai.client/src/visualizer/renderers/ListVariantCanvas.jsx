import { Fragment } from 'react'
import { OpLine, Output } from './CellsCanvas.jsx'

/**
 * Doubly linked list (null ← [•|v|•] ⇄ … ⇄ [•|v|•] → null) and circular list ([v|•] → … → [v|•] ↩ back to head).
 * State: { kind, nodes[{id, value}], pointers{head, tail, cur}, marks{position: kind}, detached, detachedAt, detachedNote,
 *          removed, output[], currentOp }.
 * Grid columns alternate node / link. Doubly: col 1 "null", col 2 head.prev arrow, node i at 3 + 2i, then the tail.next
 * arrow and "null". Circular: a spacer, node i at 2 + 2i, a spacer; the loop back to head runs underneath.
 */
export default function ListVariantCanvas({ step }) {
  const s = step.state
  const doubly = s.kind === 'doubly'
  const n = s.nodes.length
  const nodeCol = (i) => (doubly ? 3 + 2 * i : 2 + 2 * i)
  const gapCol = (g) => (doubly ? 2 + 2 * g : 1 + 2 * g)
  const links = s.nodes.flatMap((_, i) => (i < n - 1 ? ['var(--ll-col)', 'var(--ll-arrow)'] : ['var(--ll-col)']))
  const columns = (doubly
    ? ['auto', 'var(--ll-arrow)', ...links, ...(n ? ['var(--ll-arrow)', 'auto'] : [])]
    : ['var(--ll-arrow)', ...links, 'var(--ll-arrow)']).join(' ')
  const labels = {}
  for (const [name, pos] of Object.entries(s.pointers ?? {})) {
    if (pos >= 0 && pos < n) labels[pos] = labels[pos] ? `${labels[pos]}, ${name}` : name
  }
  const sequence = n === 0 ? 'empty' : s.nodes.map((x) => x.value).join(doubly ? ' ⇄ ' : ' → ') + (doubly ? '' : ' → back to head')

  return (
    <div className={`ll-view ll-view--${s.kind}`}>
      <OpLine op={s.currentOp} />
      <div className="ll-scroll">
        <div className="ll-grid ll-grid--variant" style={{ gridTemplateColumns: columns }} role="img"
          aria-label={`${doubly ? 'Doubly linked' : 'Circular'} list: ${sequence}`}>
          {s.detached && (
            <div className="ll-detached" style={{ gridColumn: gapCol(Math.min(s.detachedAt ?? 0, n)), gridRow: 1 }}>
              <Node value={s.detached.value} state="new" doubly={doubly} />
              {s.detachedNote && <span className="ll-detached__next">{s.detachedNote}</span>}
            </div>
          )}

          {n === 0 && <div className="ll-null" style={{ gridColumn: '1 / -1', gridRow: 2 }}>head = tail = null</div>}
          {doubly && n > 0 && (
            <>
              <div className="ll-null" style={{ gridColumn: 1, gridRow: 2 }}>null</div>
              <div className="ll-arrow is-left" style={{ gridColumn: 2, gridRow: 2 }} aria-hidden="true" />
            </>
          )}
          {s.nodes.map((node, i) => (
            <Fragment key={node.id}>
              <div className="ll-cell" style={{ gridColumn: nodeCol(i), gridRow: 2 }}>
                <Node value={node.value} state={s.marks?.[i]} doubly={doubly} />
              </div>
              {i < n - 1 && <div className={`ll-arrow${doubly ? ' is-double' : ''}`} style={{ gridColumn: nodeCol(i) + 1, gridRow: 2 }} aria-hidden="true" />}
              <div className="ll-ptr" style={{ gridColumn: nodeCol(i), gridRow: 3 }}>{labels[i] ?? ''}</div>
              <div className="ll-idx" style={{ gridColumn: nodeCol(i), gridRow: 5 }}>{i}</div>
            </Fragment>
          ))}
          {doubly && n > 0 && (
            <>
              <div className="ll-arrow" style={{ gridColumn: nodeCol(n - 1) + 1, gridRow: 2 }} aria-hidden="true" />
              <div className="ll-null" style={{ gridColumn: nodeCol(n - 1) + 2, gridRow: 2 }}>null</div>
            </>
          )}
          {!doubly && n > 0 && (
            <div className={`ll-loop${n === 1 ? ' is-self' : ''}`} style={{ gridColumn: `${nodeCol(0)} / ${nodeCol(n - 1) + 1}`, gridRow: 4 }}
              aria-hidden="true">
              <span className="ll-loop__label">tail.next → head</span>
            </div>
          )}
        </div>
      </div>
      {s.removed && (
        <div className="ll-removed" key={s.removed.id}>
          <span className="ll-removed__label">Unlinked</span>
          <Node value={s.removed.value} state="removed" doubly={doubly} />
        </div>
      )}
      <Output items={s.output} />
    </div>
  )
}

function Node({ value, state, doubly }) {
  return (
    <div className={`ll-node${doubly ? ' ll-node--doubly' : ''}`} data-state={state ?? 'idle'}>
      {doubly && <span className="ll-node__next ll-node__prev" aria-hidden="true">•</span>}
      <span className="ll-node__val">{value}</span>
      <span className="ll-node__next" aria-hidden="true">•</span>
    </div>
  )
}
