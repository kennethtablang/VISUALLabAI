import { Fragment, useEffect, useRef, useState } from 'react'
import { Link, useLocation } from 'react-router'
import { AI_PROBLEM, api, isAbort } from '../api/client.js'
import { useAuth } from '../auth/AuthContext.js'
import Markdown from '../components/Markdown.jsx'
import Segmented from '../components/Segmented.jsx'
import { Chevron, SendIcon, ThumbDownIcon, ThumbUpIcon, UpDownIcon } from '../components/Icons.jsx'
import { useLocalStorage } from '../lib/useLocalStorage.js'

const DEFAULT_SUGGESTIONS = ['Why does this step happen?', 'What’s the worst case?', 'Quiz me']

const NOTE = { low: 'Low quota', exhausted: 'Limit reached', offline: 'Offline', 'no-key': 'Not set up', disabled: 'Off' }
const DOT = { available: 'ok', low: 'low' }

/**
 * AI Tutor card (design handoff §3.2): Explain This Step (AI-01), Ask About This Step with streaming (AI-02,
 * GW-13), the model picker (AI-11) and the student's remaining quota (GW-07). When no provider is reachable it
 * shows the GW-10 state and everything else on the page keeps working.
 *
 * @param context {topicKey, input, stepIndex, suggestions} for the step on screen, or null while loading.
 */
export default function AiTutorPanel({ context }) {
  const { user } = useAuth()
  const location = useLocation()
  const [level, setLevel] = useLocalStorage('vl.ai.level', 'Standard')   // AI-01 levels
  const [status, setStatus] = useState(null)
  const [thread, setThread] = useState([])
  const [question, setQuestion] = useState('')
  const [busy, setBusy] = useState(false)
  const [pickerOpen, setPickerOpen] = useState(false)
  const nextId = useRef(1)
  const inFlight = useRef(null)
  const threadRef = useRef(null)
  const pickerRef = useRef(null)
  const userKey = user?.id ?? 'guest'

  useEffect(() => {
    const ctrl = new AbortController()
    api.aiStatus(ctrl.signal)
      .then(setStatus)
      .catch((e) => {
        if (!isAbort(e)) setStatus({ available: false, signedIn: userKey !== 'guest', providers: [] })
      })
    return () => ctrl.abort()
  }, [userKey])

  useEffect(() => () => inFlight.current?.abort(), [])

  useEffect(() => {
    const el = threadRef.current
    if (el) el.scrollTop = el.scrollHeight
  }, [thread])

  useEffect(() => {
    if (!pickerOpen) return
    const onDown = (e) => { if (!pickerRef.current?.contains(e.target)) setPickerOpen(false) }
    const onKey = (e) => { if (e.key === 'Escape') setPickerOpen(false) }
    document.addEventListener('pointerdown', onDown)
    document.addEventListener('keydown', onKey)
    return () => { document.removeEventListener('pointerdown', onDown); document.removeEventListener('keydown', onKey) }
  }, [pickerOpen])

  const signedIn = !!user
  const ready = status !== null
  const quotaLeft = status?.quota?.remaining
  const canAsk = ready && status.available && signedIn && status.noticeAccepted && !!context && !busy && quotaLeft !== 0

  const ask = async (kind, text) => {
    if (!context) return
    const step = context.stepIndex + 1
    const userId = nextId.current++
    const aiId = nextId.current++
    setThread((t) => [...t,
      { id: userId, role: 'user', text: kind === 'explain' ? `Explain step ${step}.` : text },
      { id: aiId, role: 'ai', text: '', pending: true, step }])
    setBusy(true)
    inFlight.current?.abort()
    const ctrl = new AbortController()
    inFlight.current = ctrl
    const patch = (p) => setThread((t) => t.map((m) => (m.id === aiId ? { ...m, ...(typeof p === 'function' ? p(m) : p) } : m)))
    const body = { topicKey: context.topicKey, input: context.input, stepIndex: context.stepIndex, level }

    try {
      const answer = kind === 'explain'
        ? await api.explain(body, ctrl.signal)
        : await api.chat({ ...body, question: text }, {
          signal: ctrl.signal,
          onDelta: (d) => patch((m) => ({ text: m.text + d, pending: false })),
        })
      patch({ text: answer.text, pending: false, answer })
      if (answer.quotaRemaining != null) {
        setStatus((s) => (s?.quota ? { ...s, quota: { ...s.quota, remaining: answer.quotaRemaining } } : s))
      }
    } catch (e) {
      if (isAbort(e)) return
      if (e.problem?.type === AI_PROBLEM.notice) setStatus((s) => ({ ...s, noticeAccepted: false }))
      if (e.problem?.type === AI_PROBLEM.quota) setStatus((s) => (s?.quota ? { ...s, quota: { ...s.quota, remaining: 0 } } : s))
      patch({ pending: false, error: e.message })
    } finally {
      if (inFlight.current === ctrl) setBusy(false)
    }
  }

  const submit = (e) => {
    e.preventDefault()
    const q = question.trim()
    if (!q || !canAsk) return
    setQuestion('')
    ask('chat', q)
  }

  const pick = async (modelId) => {
    setPickerOpen(false)
    try { setStatus(await api.setAiModel(modelId)) } catch { /* keep the old choice */ }
  }

  const acceptNotice = async () => {
    await api.acceptAiNotice()
    setStatus((s) => ({ ...s, noticeAccepted: true }))
  }

  const rate = async (msg, helpful) => {
    setThread((t) => t.map((m) => (m.id === msg.id ? { ...m, rated: helpful } : m)))
    try { await api.aiFeedback(msg.answer.cacheId, helpful) } catch { /* feedback is best-effort */ }
  }

  // Model row (AI-11)
  const models = status?.providers?.flatMap((p) => p.models) ?? []
  const selected = models.find((m) => m.id === status?.selectedModelId)
  const modelLabel = !ready ? '…' : !status.available ? 'Offline' : selected ? selected.displayName : 'Auto'
  const dot = !ready || !status.available ? 'offline' : DOT[selected?.status ?? 'available'] ?? 'offline'
  const canPick = ready && status.canChooseModel && models.length > 0

  return (
    <>
      <h2 className="list-header list-header--spaced">AI Tutor</h2>
      <section aria-label="AI tutor" className="card ai-card" ref={pickerRef}>
        <button type="button" className="ai-model-row t" disabled={!canPick} aria-haspopup="menu" aria-expanded={pickerOpen}
          onClick={() => setPickerOpen((o) => !o)}>
          <span className="ai-model-row__label">Model</span>
          <span className={`status-dot status-dot--${dot}`} aria-hidden="true" />
          <span className="ai-model-row__value">{modelLabel}</span>
          {canPick && <UpDownIcon />}
        </button>

        {pickerOpen && (
          <div role="menu" aria-label="Choose AI model" className="menu glass ai-picker">
            <button type="button" role="menuitemradio" aria-checked={!selected} className="picker-item t" onClick={() => pick(null)}>
              <span className="picker-check" aria-hidden="true">{!selected && '✓'}</span>
              <span>
                <span className="picker-title">Auto</span>
                <span className="picker-sub">Fastest provider with free quota left</span>
              </span>
            </button>
            {status.providers.map((p) => (
              <Fragment key={p.name}>
                <div className="menu__gap" />
                <div className="picker-provider"><span>{p.name}</span><span>{p.quotaText}</span></div>
                {p.models.map((m) => (
                  <button key={m.id} type="button" role="menuitemradio" aria-checked={selected?.id === m.id}
                    className="picker-item picker-item--model t" disabled={!m.available} onClick={() => pick(m.id)}>
                    <span className="picker-check" aria-hidden="true">{selected?.id === m.id && '✓'}</span>
                    <span className="picker-model">{m.displayName}</span>
                    <span className="picker-note">{NOTE[m.status] ?? ''}</span>
                  </button>
                ))}
              </Fragment>
            ))}
            {status.canManage && (
              <>
                <div className="menu__gap" />
                <Link to="/settings/ai" className="picker-manage">Manage Providers…<Chevron size={11} /></Link>
              </>
            )}
          </div>
        )}

        <div className="ai-body">
          <Segmented label="Explanation level" stretch value={level} onChange={setLevel}
            options={['Beginner', 'Standard', 'Technical']} />

          {ready && !status.available && (
            <div className="ai-unavailable" role="status">
              <strong>AI temporarily unavailable</strong>
              <span>No AI provider is reachable right now. The animation, code highlighting and step narration all work without it.</span>
            </div>
          )}
          {ready && status.available && !signedIn && (
            <div className="ai-unavailable" role="status">
              <strong>Sign in to ask the AI tutor</strong>
              <span>
                Everything else on this page works without an account.{' '}
                <Link to={`/login?returnUrl=${encodeURIComponent(location.pathname + location.search)}`}>Sign in</Link>
              </span>
            </div>
          )}
          {ready && status.available && signedIn && !status.noticeAccepted && (
            <div className="ai-notice" role="region" aria-label="AI usage notice">
              <strong>Before you ask</strong>
              <span>
                Questions are answered by third-party AI services (such as Google Gemini or Groq), which may use them
                under their own terms. Your name, email and student number are never sent. Please don’t type personal
                details. AI answers can be wrong; the animation is always the correct state.
              </span>
              <button type="button" className="btn-filled" onClick={acceptNotice}>OK, Got It</button>
            </div>
          )}

          {thread.length > 0 && (
            <div className="ai-thread" ref={threadRef} aria-live="polite">
              {thread.map((m) => (m.role === 'user'
                ? <div key={m.id} className="bubble bubble--me">{m.text}</div>
                : <AiMessage key={m.id} msg={m} onRate={rate} />))}
            </div>
          )}

          {ready && status.available && signedIn && status.noticeAccepted && (
            <div className="chips" role="group" aria-label="Suggested questions">
              <button type="button" className="chip chip--strong t" disabled={!canAsk} onClick={() => ask('explain')}>
                Explain step {context ? context.stepIndex + 1 : ''}
              </button>
              {(context?.suggestions ?? DEFAULT_SUGGESTIONS).map((s) => (
                <button key={s} type="button" className="chip t" disabled={!canAsk} onClick={() => ask('chat', s)}>{s}</button>
              ))}
            </div>
          )}

          <form className="ask-row" onSubmit={submit}>
            <label className="ask-field">
              <input aria-label="Ask about this step" placeholder="Ask about this step" maxLength={500}
                value={question} onChange={(e) => setQuestion(e.target.value)}
                disabled={!ready || !status.available || !signedIn || !status.noticeAccepted || quotaLeft === 0} />
            </label>
            <button type="submit" className="send-btn" aria-label="Send question" disabled={!canAsk || !question.trim()}>
              <SendIcon />
            </button>
          </form>

          {status?.quota && (
            <p className={`ai-quota${quotaLeft === 0 ? ' is-empty' : ''}`}>
              {quotaLeft === 0
                ? 'You’ve used today’s AI requests. They reset at midnight.'
                : `${quotaLeft} of ${status.quota.limit} AI requests left today. Answers others already got are free.`}
            </p>
          )}
        </div>
      </section>
    </>
  )
}

function AiMessage({ msg, onRate }) {
  const a = msg.answer
  const source = a ? (a.fromCache ? 'cached' : `${a.provider} · ${a.model}`) : null
  return (
    <div className="ai-msg">
      <div className={`bubble bubble--ai${msg.error && !msg.text ? ' bubble--error' : ''}`}>
        {msg.pending && <span className="typing" aria-label="Thinking"><i /><i /><i /></span>}
        {msg.text && <Markdown text={msg.text} />}
        {msg.error && <p className="bubble__error" role="alert">{msg.error}</p>}
      </div>
      {a && (
        <div className="ai-meta">
          <span className="ai-meta__src">
            <span className="ai-badge">AI-generated</span> · {source}{a.wasFallback ? ' (fallback)' : ''}
          </span>
          {a.cacheId != null && (
            <>
              <button type="button" className="rate-btn" aria-label="Helpful" aria-pressed={msg.rated === true}
                onClick={() => onRate(msg, true)}><ThumbUpIcon /></button>
              <button type="button" className="rate-btn" aria-label="Not helpful" aria-pressed={msg.rated === false}
                onClick={() => onRate(msg, false)}><ThumbDownIcon /></button>
            </>
          )}
        </div>
      )}
    </div>
  )
}
