import { useCallback, useEffect, useRef, useState } from 'react'
import { api, isAbort } from '../api/client.js'
import AiTutorPanel from './AiTutorPanel.jsx'
import CodePanel from './CodePanel.jsx'
import PlaybackBar from './PlaybackBar.jsx'
import ShortcutsHelp from './ShortcutsHelp.jsx'
import { usePlayback } from './usePlayback.js'

const TYPING = 'input, textarea, select, [contenteditable="true"]'

/** Extra fields after the main one (Find, Capacity, Start with, Order, Kind); each module describes its own. */
const extrasOf = (module) => module.input.extras ?? (module.input.extra ? [module.input.extra] : [])
const extraTextsOf = (module, input) => extrasOf(module).map((f) => (input ? f.toText(input) : ''))

/**
 * The visualizer screen body (design handoff §3.2): canvas + playback + input on the left,
 * code / variables / AI tutor on the right. Steps come from the server; the client only renders.
 */
export default function VisualizerWorkspace({ topic, module, initialStep = 0 }) {
  const [request, setRequest] = useState(() => ({
    input: topic.scenarios.find((s) => s.isDefault)?.input ?? module.input.presets[0].make(),
    startAt: initialStep,
  }))
  const [settled, setSettled] = useState(null)   // last request the server answered (ok or not)
  const [seq, setSeq] = useState(null)          // StepSequence from the server
  const [seqInput, setSeqInput] = useState(null) // the input that produced seq
  const [loadError, setLoadError] = useState(null)
  const [text, setText] = useState(() => module.input.toText(request.input))
  const [extraTexts, setExtraTexts] = useState(() => extraTextsOf(module, request.input))
  const [inputError, setInputError] = useState('')
  const [helpOpen, setHelpOpen] = useState(false)
  const canvasRef = useRef(null)

  const pb = usePlayback(seq?.totalSteps ?? 0, initialStep)
  const { jump } = pb
  const pending = settled !== request

  // Ask the server's step generator for steps. If it rejects the input, keep the current animation.
  useEffect(() => {
    const ctrl = new AbortController()
    api.steps(module.key, request.input, ctrl.signal)
      .then((data) => {
        setSeq(data)
        setSeqInput(request.input)
        setText(module.input.toText(request.input))
        setExtraTexts(extraTextsOf(module, request.input))
        setInputError('')
        setLoadError(null)
        jump(request.startAt)
        setSettled(request)
      })
      .catch((e) => {
        if (isAbort(e)) return
        if (e.status === 400) setInputError(e.message)
        else setLoadError(e)
        setSettled(request)
      })
    return () => ctrl.abort()
  }, [request, module, jump])

  const run = (input) => setRequest({ input, startAt: 0 })

  const submitWith = (extras) => {
    const parsed = module.input.fromText(text, ...extras)
    if (parsed.error) { setInputError(parsed.error); return }
    run(parsed.input)
  }

  const submit = (e) => {
    e.preventDefault()
    submitWith(extraTexts)
  }

  // A choice (such as traversal order) re-runs straight away; typed fields wait for Visualize.
  const setExtra = (i, value) => setExtraTexts((all) => all.map((v, j) => (j === i ? value : v)))
  const choose = (i, value) => {
    const next = extraTexts.map((v, j) => (j === i ? value : v))
    setExtraTexts(next)
    submitWith(next)
  }

  const toggleFullscreen = useCallback(() => {
    if (document.fullscreenElement) document.exitFullscreen()
    else canvasRef.current?.requestFullscreen?.()
  }, [])

  // Keyboard shortcuts (FR-VIS-14). Ignored while typing or when a modifier is held.
  useEffect(() => {
    const onKey = (e) => {
      if (e.defaultPrevented || e.ctrlKey || e.metaKey || e.altKey) return
      const el = e.target instanceof Element ? e.target : null
      if (el?.closest(TYPING)) return
      switch (e.key) {
        case ' ':
          if (el?.closest('button, a, [role="button"]')) return // let Space press the focused control
          e.preventDefault(); pb.toggle(); break
        case 'ArrowLeft': e.preventDefault(); pb.prev(); break
        case 'ArrowRight': e.preventDefault(); pb.next(); break
        case 'Home': e.preventDefault(); pb.first(); break
        case 'End': e.preventDefault(); pb.last(); break
        case 'r': case 'R': pb.first(); break
        case '+': case '=': pb.faster(); break
        case '-': case '_': pb.slower(); break
        case 'f': case 'F': toggleFullscreen(); break
        case '?': setHelpOpen((o) => !o); break
        case 'Escape': setHelpOpen(false); break
        default:
      }
    }
    window.addEventListener('keydown', onKey)
    return () => window.removeEventListener('keydown', onKey)
  }, [pb, toggleFullscreen])

  const step = seq?.steps[pb.index] ?? null
  const prevStep = seq && pb.index > 0 ? seq.steps[pb.index - 1] : null
  const Canvas = module.Canvas

  return (
    <div className="workspace">
      <main className="workspace__main">
        <section ref={canvasRef} aria-label="Visualization" className="canvas" title="Press ? for keyboard shortcuts">
          <div className="canvas__top">
            <ul className="legend" aria-label="Legend">
              {module.legend.map((l) => (
                <li key={l.label}><span className={`swatch swatch--${l.swatch}`} aria-hidden="true" />{l.label}</li>
              ))}
            </ul>
            {step && (
              <dl className="counters">
                {module.counters(step).map((c) => (
                  <div key={c.label}><dt>{c.label}</dt><dd>{c.value}</dd></div>
                ))}
              </dl>
            )}
          </div>

          {/* FR-VIS-09 / NFR-USE-04: template narration, announced to screen readers */}
          <div className="narration" aria-live="polite">
            {step && <p key={step.index} className="note-in">{step.narration}</p>}
            {!step && loadError && <p role="alert" className="error-text">Couldn’t generate steps: {loadError.message}</p>}
            {!step && !loadError && <p className="muted">Preparing the visualization…</p>}
          </div>

          <div className="canvas__stage">{step && <Canvas step={step} prevStep={prevStep} />}</div>

          <PlaybackBar pb={pb} disabled={!seq} />
          {helpOpen && <ShortcutsHelp onClose={() => setHelpOpen(false)} />}
        </section>

        <form className="card input-card" onSubmit={submit} aria-busy={pending}>
          <label className="input-card__field">
            <span>{module.input.label}</span>
            <input value={text} onChange={(e) => setText(e.target.value)} spellCheck="false"
              aria-invalid={inputError ? 'true' : undefined} aria-describedby={inputError ? 'input-error' : undefined} />
          </label>
          {extrasOf(module).map((field, i) => (
            <label key={field.label} className={`input-card__field input-card__field--extra${field.wide ? ' is-wide' : ''}`}>
              <span>{field.label}</span>
              {field.options ? (
                <select value={extraTexts[i] ?? ''} onChange={(e) => choose(i, e.target.value)}>
                  {field.options.map((o) => <option key={o.value} value={o.value}>{o.label}</option>)}
                </select>
              ) : (
                <input value={extraTexts[i] ?? ''} onChange={(e) => setExtra(i, e.target.value)}
                  inputMode={field.inputMode ?? (field.wide ? undefined : 'numeric')}
                  spellCheck="false" aria-invalid={inputError ? 'true' : undefined} />
              )}
            </label>
          ))}
          {module.input.presets.map((p) => (
            <button key={p.label} type="button" className="btn-tinted t" onClick={() => run(p.make())}>{p.label}</button>
          ))}
          <button type="submit" className="btn-filled t">Visualize</button>
          {inputError && <div id="input-error" className="input-card__error" role="alert">{inputError}</div>}
        </form>
      </main>

      <aside className="workspace__inspector">
        <CodePanel seq={seq} step={step} />
        <AiTutorPanel key={seq?.inputHash ?? 'none'} context={seq ? {
          topicKey: module.key,
          input: seqInput,
          stepIndex: pb.index,
          suggestions: module.ai?.suggestions,
        } : null} />
      </aside>
    </div>
  )
}
