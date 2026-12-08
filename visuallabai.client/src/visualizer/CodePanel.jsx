import { useEffect, useRef } from 'react'
import { useLocalStorage } from '../lib/useLocalStorage.js'
import Segmented from '../components/Segmented.jsx'

const LANG_LABELS = { pseudo: 'Pseudo', java: 'Java', csharp: 'C#' }

/** Code listing with the current line highlighted (FR-VIS-06/07) and the variables grid (FR-VIS-08). */
export default function CodePanel({ seq, step }) {
  const [lang, setLang] = useLocalStorage('vl.code.lang', 'pseudo')
  const langs = Object.keys(seq?.code ?? {}).sort((a, b) =>
    Object.keys(LANG_LABELS).indexOf(a) - Object.keys(LANG_LABELS).indexOf(b))
  const current = langs.includes(lang) ? lang : langs[0]
  const lines = current ? seq.code[current] : []
  const vars = Object.entries(step?.variables ?? {})
  const listRef = useRef(null)
  const activeLine = step?.codeLine ?? 0

  // Long listings scroll inside the card on wide screens; keep the current line visible without moving the page.
  useEffect(() => {
    const list = listRef.current
    const row = activeLine > 0 ? list?.children[activeLine - 1] : null
    if (!list || !row || list.scrollHeight <= list.clientHeight) return
    const top = row.offsetTop // the list is position: relative, so this is measured from its top
    if (top < list.scrollTop || top + row.offsetHeight > list.scrollTop + list.clientHeight) {
      list.scrollTo({ top: Math.max(0, top - list.clientHeight / 3), behavior: 'smooth' })
    }
  }, [activeLine, current])

  return (
    <>
      <div className="inspector-header">
        <h2 className="list-header list-header--flush">Code</h2>
        {langs.length > 1 && (
          <Segmented label="Code language" size="sm" value={current} onChange={setLang}
            options={langs.map((l) => ({ value: l, label: LANG_LABELS[l] ?? l }))} />
        )}
      </div>
      <section aria-label="Code" className="card code-card">
        <ol className="code-lines" ref={listRef}>
          {lines.map((text, i) => {
            const active = step?.codeLine === i + 1
            return (
              <li key={i} className={`code-line t${active ? ' is-active' : ''}`} aria-current={active ? 'step' : undefined}>
                <span className="code-line__no" aria-hidden="true">{i + 1}</span>
                <code className="code-line__text">{text}</code>
              </li>
            )
          })}
        </ol>
        {vars.length > 0 && (
          <>
            <div className="hairline" />
            <dl className="vars" style={{ '--var-cols': Math.min(vars.length, 5) }}>
              {vars.map(([k, v]) => (
                <div key={k}><dt>{k}</dt><dd>{v ?? '–'}</dd></div>
              ))}
            </dl>
          </>
        )}
      </section>
    </>
  )
}
