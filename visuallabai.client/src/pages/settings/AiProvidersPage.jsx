import { Fragment, useEffect, useState } from 'react'
import { api, isAbort } from '../../api/client.js'
import Segmented from '../../components/Segmented.jsx'
import { ArrowDownIcon, ArrowUpIcon, PlusCircleIcon, ShieldCheckIcon } from '../../components/Icons.jsx'

const ROUTING = [
  { value: 'Auto', label: 'Auto' },
  { value: 'FixedModel', label: 'Fixed Model' },
  { value: 'PerFeature', label: 'Per Feature' },
]
const ROLE_LABEL = { Chat: 'Chat', Narration: 'Narration', QuizDraft: 'Quiz drafts', Commands: 'Commands' }
const FEATURE_FIELD = { Chat: 'chatModelId', Narration: 'narrationModelId', QuizDraft: 'quizDraftModelId', Commands: 'commandsModelId' }
const STATUS_LABEL = { available: 'Available', low: 'Low quota', exhausted: 'Limit reached', offline: 'Offline', 'no-key': 'Key not set', disabled: 'Off' }
const DOT = { available: 'ok', low: 'low' }
const SOURCE_COLORS = ['var(--accent)', 'var(--indigo)', 'var(--orange)', 'var(--gray)']

const providerForm = (p) => ({
  name: p?.name ?? '', baseUrl: p?.baseUrl ?? '', apiKeySecretRef: p?.apiKeySecretRef ?? '',
  resetTimeZone: p?.resetTimeZone ?? 'UTC', isLocal: p?.isLocal ?? false, isEnabled: p?.isEnabled ?? true,
})
const modelForm = (m) => ({
  modelKey: m?.modelKey ?? '', displayName: m?.displayName ?? '', roles: m?.roles ?? ['Chat', 'Narration'],
  rpmLimit: m?.rpmLimit ?? 10, rpdLimit: m?.rpdLimit ?? '', maxOutputTokens: m?.maxOutputTokens ?? 1024,
  isEnabled: m?.isEnabled ?? true, studentSelectable: m?.studentSelectable ?? true,
})
const roleText = (roles) => {
  const t = roles.map((r) => ROLE_LABEL[r] ?? r).join(', ').toLowerCase()
  return t ? t[0].toUpperCase() + t.slice(1) : 'No feature'
}

/** Settings → AI Providers (FR-ADM-04, GW-17..19; design: settings-ai-providers.png). */
export default function AiProvidersPage() {
  const [data, setData] = useState(null)
  const [loadError, setLoadError] = useState('')
  const [notice, setNotice] = useState('')
  const [sheet, setSheet] = useState(null)   // { kind: 'provider'|'model', provider?, model? }
  const [tests, setTests] = useState({})     // providerId -> { busy } | { ok, message }

  useEffect(() => { document.title = 'AI Providers · Settings · VisuaLab AI' }, [])

  useEffect(() => {
    const ctrl = new AbortController()
    api.aiOverview(ctrl.signal).then(setData).catch((e) => { if (!isAbort(e)) setLoadError(e.message) })
    return () => ctrl.abort()
  }, [])

  /** Runs a change; on failure shows why and reloads the real state. */
  const change = async (fn) => {
    setNotice('')
    try {
      setData(await fn())
    } catch (e) {
      setNotice(e.message)
      api.aiOverview().then(setData).catch(() => {})
    }
  }

  if (loadError) return <div className="settings-page"><h1 className="large-title">AI Providers</h1><div className="card notice" role="alert">{loadError}</div></div>
  if (!data) return <div className="settings-page"><h1 className="large-title">AI Providers</h1><p className="page-loading">Loading…</p></div>

  const s = data.settings
  const saveSettings = (patch) => {
    const next = { ...s, ...patch }
    setData((d) => ({ ...d, settings: next }))
    change(() => api.aiSaveSettings(next))
  }
  const allModels = data.providers.flatMap((p) => p.models.map((m) => ({ ...m, provider: p })))

  const test = async (p) => {
    setTests((t) => ({ ...t, [p.id]: { busy: true } }))
    try {
      const r = await api.aiTestProvider(p.id)
      setTests((t) => ({ ...t, [p.id]: r }))
      api.aiOverview().then(setData).catch(() => {})
    } catch (e) {
      setTests((t) => ({ ...t, [p.id]: { ok: false, message: e.message } }))
    }
  }

  const modelSelect = (value, onChange, { allowAuto = false, label } = {}) => (
    <select value={value ?? ''} onChange={(e) => onChange(e.target.value === '' ? null : Number(e.target.value))} aria-label={label}>
      {allowAuto ? <option value="">Auto order</option> : <option value="" disabled>Choose a model</option>}
      {data.providers.map((p) => (
        <optgroup key={p.id} label={p.name}>
          {p.models.map((m) => <option key={m.id} value={m.id}>{m.displayName}</option>)}
        </optgroup>
      ))}
    </select>
  )

  return (
    <div className="settings-page settings-page--wide">
      <h1 className="large-title">AI Providers</h1>
      <p className="settings-lead">
        Choose how AI requests are routed across free-tier providers. Limits change often, so you can edit every
        value here without redeploying.
      </p>
      {notice && <div className="card notice notice--warn" role="alert">{notice}</div>}

      <div className="ai-admin">
        <div className="ai-admin__main">
          <h2 className="list-header">Routing</h2>
          <div className="list">
            <div className="list-row routing-row">
              <Segmented label="Routing mode" stretch value={s.routingMode} options={ROUTING}
                onChange={(routingMode) => {
                  if (routingMode === 'FixedModel' && !s.fixedModelId) {
                    const first = allModels.find((m) => m.status === 'available')
                      ?? allModels.find((m) => m.isEnabled && m.provider.isEnabled) ?? allModels[0]
                    saveSettings({ routingMode, fixedModelId: first?.id ?? null })
                  } else saveSettings({ routingMode })
                }} />
            </div>
            {s.routingMode === 'FixedModel' && (
              <label className="list-row setting-row">
                <span className="setting-row__text"><span className="setting-row__title">Model for Every Request</span>
                  <span className="setting-row__sub">No switching, even on rate limits.</span></span>
                {modelSelect(s.fixedModelId, (id) => saveSettings({ fixedModelId: id }), { label: 'Model for every request' })}
              </label>
            )}
            {s.routingMode === 'PerFeature' && data.featureRoles.map((f) => (
              <label key={f} className="list-row setting-row">
                <span className="setting-row__text"><span className="setting-row__title">{ROLE_LABEL[f]}</span>
                  <span className="setting-row__sub">Tried first, then the order below.</span></span>
                {modelSelect(s[FEATURE_FIELD[f]], (id) => saveSettings({ [FEATURE_FIELD[f]]: id }), { allowAuto: true, label: `${ROLE_LABEL[f]} model` })}
              </label>
            ))}
            <ToggleRow title="Fall Back on Rate Limits" sub="On a 429 or error, try the next provider."
              checked={s.fallbackOnRateLimit} disabled={s.routingMode === 'FixedModel'}
              onChange={(v) => saveSettings({ fallbackOnRateLimit: v })} />
            <ToggleRow title="Use Cached Answers First" sub="Same step, level and language reuse an answer."
              checked={s.useCacheFirst} onChange={(v) => saveSettings({ useCacheFirst: v })} />
            <ToggleRow title="Use Lab Server When Offline" sub="Switch to the local model if the internet drops."
              checked={s.useLocalWhenOffline} onChange={(v) => saveSettings({ useLocalWhenOffline: v })} />
            <ToggleRow title="Let Students Choose a Model" sub="Shows the Model menu in the AI Tutor."
              checked={s.studentsMayChooseModel} disabled={s.routingMode === 'FixedModel'}
              onChange={(v) => saveSettings({ studentsMayChooseModel: v })} />
            <div className="list-row setting-row">
              <span className="setting-row__text"><span className="setting-row__title">Daily limit per student</span>
                <span className="setting-row__sub">Cached answers don’t count.</span></span>
              <span className="stepper-value" aria-live="polite">{s.dailyStudentLimit}</span>
              <span className="stepper" role="group" aria-label="Daily limit per student">
                <button type="button" aria-label="Decrease" disabled={s.dailyStudentLimit <= 0}
                  onClick={() => saveSettings({ dailyStudentLimit: Math.max(0, s.dailyStudentLimit - 5) })}>−</button>
                <button type="button" aria-label="Increase"
                  onClick={() => saveSettings({ dailyStudentLimit: Math.min(1000, s.dailyStudentLimit + 5) })}>+</button>
              </span>
            </div>
          </div>
          <p className="list-footer">
            {s.routingMode === 'FixedModel'
              ? 'Every request goes to the chosen model.'
              : 'Requests go to the first provider below that still has quota.'}
          </p>

          <h2 className="list-header list-header--gap">Providers · Tried in This Order</h2>
          <div className="provider-cards">
            {data.providers.map((p, i) => (
              <ProviderCard key={p.id} p={p} index={i} count={data.providers.length} test={tests[p.id]}
                localOff={p.isLocal && !s.useLocalWhenOffline}
                onMove={(dir) => change(() => api.aiMoveProvider(p.id, dir))}
                onTest={() => test(p)}
                onEdit={() => setSheet({ kind: 'provider', provider: p })}
                onAddModel={() => setSheet({ kind: 'model', provider: p })}
                onEditModel={(m) => setSheet({ kind: 'model', provider: p, model: m })}
                onToggleModel={(m) => change(() => api.aiUpdateModel(m.id, { ...modelForm(m), isEnabled: !m.isEnabled }))} />
            ))}
            <button type="button" className="card add-provider t" onClick={() => setSheet({ kind: 'provider' })}>
              <PlusCircleIcon />Add Provider…
            </button>
          </div>
          <p className="list-footer">
            Any OpenAI-compatible endpoint can be added. API keys stay in server secrets and are never sent to browsers.
          </p>
        </div>

        <aside className="ai-admin__side">
          <h2 className="list-header">Today</h2>
          <div className="card today-grid">
            <Stat label="Requests" value={data.today.requests.toLocaleString()} />
            <Stat label="From cache" value={`${data.today.fromCachePercent}%`} tone="good" />
            <Stat label="Fallbacks" value={data.today.fallbacks.toLocaleString()} />
            <Stat label="Rate limited" value={data.today.rateLimited.toLocaleString()} tone="warn" />
          </div>

          <h2 className="list-header list-header--gap">By Source</h2>
          <div className="card sources">
            {data.bySource.length === 0 && <p className="muted sources__empty">No AI requests yet today.</p>}
            {data.bySource.map((src, i) => {
              const max = Math.max(...data.bySource.map((x) => x.count))
              const color = src.source === 'Cache' ? 'var(--green)' : SOURCE_COLORS[(i - (data.bySource[0]?.source === 'Cache' ? 1 : 0)) % SOURCE_COLORS.length]
              return (
                <div key={src.source} className="source-row">
                  <div className="source-row__top"><span>{src.source}</span><span>{src.count.toLocaleString()}</span></div>
                  <div className="meter"><span style={{ width: `${(100 * src.count) / max}%`, background: color }} /></div>
                </div>
              )
            })}
          </div>
          <p className="list-footer">Answers served today, on the school’s clock.</p>

          <h2 className="list-header list-header--gap">What Students See</h2>
          <StudentPreview data={data} />
          <p className="list-footer">Students pick from enabled models in the AI Tutor’s Model menu.</p>

          <h2 className="list-header list-header--gap">Privacy</h2>
          <div className="card privacy-card">
            <ShieldCheckIcon />
            <p>Names, emails and student numbers are removed before any prompt leaves the server. Some free tiers
              may use prompts to improve their products.</p>
          </div>
        </aside>
      </div>

      {sheet?.kind === 'provider' && (
        <ProviderSheet provider={sheet.provider} onClose={() => setSheet(null)}
          onSave={async (form) => {
            setData(sheet.provider ? await api.aiUpdateProvider(sheet.provider.id, form) : await api.aiCreateProvider(form))
            setSheet(null)
          }}
          onDelete={async () => { setData(await api.aiDeleteProvider(sheet.provider.id)); setSheet(null) }} />
      )}
      {sheet?.kind === 'model' && (
        <ModelSheet provider={sheet.provider} model={sheet.model} roles={data.featureRoles} onClose={() => setSheet(null)}
          onSave={async (form) => {
            setData(sheet.model ? await api.aiUpdateModel(sheet.model.id, form) : await api.aiCreateModel(sheet.provider.id, form))
            setSheet(null)
          }}
          onDelete={async () => { setData(await api.aiDeleteModel(sheet.model.id)); setSheet(null) }} />
      )}
    </div>
  )
}

function ToggleRow({ title, sub, checked, onChange, disabled }) {
  const id = `t-${title.replace(/\W+/g, '-')}`
  return (
    <div className="list-row setting-row">
      <span className="setting-row__text" id={id}>
        <span className="setting-row__title">{title}</span>
        <span className="setting-row__sub">{sub}</span>
      </span>
      <button type="button" className="switch" role="switch" aria-checked={checked} aria-labelledby={id}
        disabled={disabled} onClick={() => onChange(!checked)} />
    </div>
  )
}

function Stat({ label, value, tone }) {
  return (
    <div className="stat">
      <div className="stat__label">{label}</div>
      <div className={`stat__value${tone ? ` stat__value--${tone}` : ''}`}>{value}</div>
    </div>
  )
}

function ProviderCard({ p, index, count, test, localOff, onMove, onTest, onEdit, onAddModel, onEditModel, onToggleModel }) {
  const where = p.isLocal ? hostOf(p.baseUrl) : p.apiStyle
  const limits = p.resetsAt ? `resets ${p.resetsAt}` : p.isLocal ? 'no quota' : 'limits per model'
  const status = localOff ? 'disabled' : p.status
  return (
    <section className="card provider-card" aria-label={p.name}>
      <header className="provider-card__head">
        <span className="priority-badge" aria-label={`Priority ${index + 1}`}>{index + 1}</span>
        <div className="provider-card__title">
          <button type="button" className="link-btn provider-card__name" onClick={onEdit}>{p.name}</button>
          <div className="provider-card__status">
            <span className={`status-dot status-dot--${DOT[status] ?? 'offline'}`} aria-hidden="true" />
            {localOff ? 'Off (lab server disabled above)' : STATUS_LABEL[status] ?? status} · {where} · {limits}
            {!p.keyConfigured && !p.isLocal && <> · <span className="warn-text">add key {p.apiKeySecretRef}</span></>}
          </div>
        </div>
        <button type="button" className="round-btn" aria-label={`Move ${p.name} up`} disabled={index === 0} onClick={() => onMove(-1)}><ArrowUpIcon /></button>
        <button type="button" className="round-btn" aria-label={`Move ${p.name} down`} disabled={index === count - 1} onClick={() => onMove(1)}><ArrowDownIcon /></button>
        <button type="button" className="btn-tinted btn-sm" onClick={onTest} disabled={test?.busy}>{test?.busy ? 'Testing…' : 'Test'}</button>
      </header>
      {test && !test.busy && (
        <p className={`test-result ${test.ok ? 'is-ok' : 'is-bad'}`} role="status">{test.message}</p>
      )}
      {(p.lastError && !test) && <p className="test-result is-bad">Last error: {p.lastError}</p>}
      {p.models.map((m) => {
        const share = m.rpdLimit ? Math.min(1, m.usedToday / m.rpdLimit) : 0
        return (
          <div key={m.id} className={`model-row${m.isEnabled ? '' : ' is-off'}`}>
            <button type="button" className="model-row__text link-btn" onClick={() => onEditModel(m)}>
              <span className="model-row__name">{m.displayName}</span>
              <span className="model-row__sub">
                {roleText(m.roles)} · {m.rpmLimit} req/min · {m.rpdLimit ? `${m.rpdLimit.toLocaleString()}/day` : 'no daily cap'}
              </span>
            </button>
            <div className="model-row__usage">
              <span>{m.rpdLimit ? `${m.usedToday.toLocaleString()} of ${m.rpdLimit.toLocaleString()}` : '—'}</span>
              <div className="meter"><span style={{ width: `${share * 100}%`, background: share >= 0.8 ? 'var(--orange)' : 'var(--accent)' }} /></div>
            </div>
            <button type="button" className="switch" role="switch" aria-checked={m.isEnabled}
              aria-label={`${m.displayName} enabled`} onClick={() => onToggleModel(m)} />
          </div>
        )
      })}
      <button type="button" className="add-model link-btn" onClick={onAddModel}>Add Model…</button>
    </section>
  )
}

function StudentPreview({ data }) {
  const s = data.settings
  const choose = s.studentsMayChooseModel && s.routingMode !== 'FixedModel'
  const models = choose
    ? data.providers.filter((p) => p.isEnabled && (!p.isLocal || s.useLocalWhenOffline))
      .flatMap((p) => p.models
        .filter((m) => m.isEnabled && m.studentSelectable && m.status !== 'no-key' && m.status !== 'disabled')
        .map((m) => ({ ...m, providerName: p.name })))
    : []
  return (
    <div className="student-preview" aria-label="Preview of the students' model menu">
      <div className="menu glass student-preview__menu">
        <div className="preview-item">
          <span className="picker-check">✓</span><span className="preview-item__name">Auto</span>
          <span className="preview-item__note">{choose ? 'Recommended' : 'Only option'}</span>
        </div>
        {models.map((m) => (
          <div key={m.id} className="preview-item">
            <span className="picker-check" />
            <span className="preview-item__name">{m.displayName}</span>
            <span className="preview-item__note">{m.providerName}</span>
          </div>
        ))}
      </div>
    </div>
  )
}

function Sheet({ title, onClose, children, footer }) {
  useEffect(() => {
    const onKey = (e) => { if (e.key === 'Escape') onClose() }
    document.addEventListener('keydown', onKey)
    return () => document.removeEventListener('keydown', onKey)
  }, [onClose])
  return (
    <div className="sheet-backdrop" onPointerDown={(e) => { if (e.target === e.currentTarget) onClose() }}>
      <div className="sheet" role="dialog" aria-modal="true" aria-labelledby="sheet-title">
        <h2 id="sheet-title" className="sheet__title">{title}</h2>
        {children}
        <div className="sheet__footer">{footer}</div>
      </div>
    </div>
  )
}

function useSheetForm(initial, onSave, onDelete) {
  const [form, setForm] = useState(initial)
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)
  const [confirmDelete, setConfirmDelete] = useState(false)
  const run = async (fn) => {
    setBusy(true)
    setError('')
    try { await fn() } catch (e) { setError(e.message); setBusy(false) }
  }
  return {
    form, error, busy, confirmDelete, setConfirmDelete,
    set: (k) => (e) => setForm((f) => ({ ...f, [k]: e.target.type === 'checkbox' ? e.target.checked : e.target.value })),
    setValue: (k, v) => setForm((f) => ({ ...f, [k]: v })),
    save: (map = (x) => x) => run(() => onSave(map(form))),
    remove: () => run(onDelete),
  }
}

function SheetButtons({ f, editing, onClose, deleteLabel }) {
  return (
    <>
      {editing && !f.confirmDelete && <button type="button" className="btn-plain btn-danger" onClick={() => f.setConfirmDelete(true)}>{deleteLabel}</button>}
      {editing && f.confirmDelete && (
        <span className="confirm-inline">
          <span className="row-sub">Delete for good?</span>
          <button type="button" className="btn-tinted btn-tinted--danger" disabled={f.busy} onClick={f.remove}>Delete</button>
        </span>
      )}
      <span className="sheet__spacer" />
      <button type="button" className="btn-plain" onClick={onClose}>Cancel</button>
      <button type="submit" form="sheet-form" className="btn-filled" disabled={f.busy}>{f.busy ? 'Saving…' : 'Save'}</button>
    </>
  )
}

function ProviderSheet({ provider, onClose, onSave, onDelete }) {
  const f = useSheetForm(providerForm(provider), onSave, onDelete)
  const ref = f.form.apiKeySecretRef.trim() || `AiKeys:${f.form.name.replace(/[^A-Za-z0-9]/g, '') || 'Name'}`
  return (
    <Sheet title={provider ? `Edit ${provider.name}` : 'Add Provider'} onClose={onClose}
      footer={<SheetButtons f={f} editing={!!provider} onClose={onClose} deleteLabel="Delete Provider…" />}>
      <form id="sheet-form" onSubmit={(e) => { e.preventDefault(); f.save() }}>
        <div className="list form-list">
          <label className="list-row form-row"><span className="form-row__label">Name</span>
            <input value={f.form.name} onChange={f.set('name')} placeholder="e.g. Groq" maxLength={80} autoFocus /></label>
          <label className="list-row form-row"><span className="form-row__label">Base URL</span>
            <input className="mono" value={f.form.baseUrl} onChange={f.set('baseUrl')} placeholder="https://api.groq.com/openai/v1" spellCheck="false" /></label>
          <label className="list-row form-row"><span className="form-row__label">Key</span>
            <input className="mono" value={f.form.apiKeySecretRef} onChange={f.set('apiKeySecretRef')}
              placeholder={f.form.isLocal ? 'Not needed' : 'AiKeys:Groq'} spellCheck="false" /></label>
          <label className="list-row form-row"><span className="form-row__label">Resets</span>
            <input value={f.form.resetTimeZone} onChange={f.set('resetTimeZone')} list="tz-list" placeholder="UTC" spellCheck="false" /></label>
          <div className="list-row form-row"><span className="form-row__label form-row__label--wide" id="lab-l">Lab server (no key, used offline)</span>
            <button type="button" className="switch" role="switch" aria-checked={f.form.isLocal} aria-labelledby="lab-l" onClick={() => f.setValue('isLocal', !f.form.isLocal)} /></div>
          <div className="list-row form-row"><span className="form-row__label form-row__label--wide" id="en-l">Enabled</span>
            <button type="button" className="switch" role="switch" aria-checked={f.form.isEnabled} aria-labelledby="en-l" onClick={() => f.setValue('isEnabled', !f.form.isEnabled)} /></div>
        </div>
        <datalist id="tz-list">
          <option value="UTC" /><option value="America/Los_Angeles" /><option value="Asia/Manila" />
        </datalist>
        {!f.form.isLocal && (
          <p className="list-footer">
            Keys are never typed here. On the server, run{' '}
            <code className="code-hint">dotnet user-secrets set "{ref}" "&lt;your key&gt;"</code>{' '}
            in VISUALLabAI.Server, or set the environment variable <code className="code-hint">{ref.replaceAll(':', '__')}</code>.
            {provider && (provider.keyConfigured ? ' A key is set for this provider.' : ' No key is set yet.')}
          </p>
        )}
        <p className="list-footer">Resets: the time zone whose midnight resets the daily limits (Gemini: America/Los_Angeles).</p>
        {f.error && <p className="form-error" role="alert">{f.error}</p>}
      </form>
    </Sheet>
  )
}

function ModelSheet({ provider, model, roles, onClose, onSave, onDelete }) {
  const f = useSheetForm(modelForm(model), onSave, onDelete)
  const toggleRole = (r) => f.setValue('roles', f.form.roles.includes(r) ? f.form.roles.filter((x) => x !== r) : [...f.form.roles, r])
  const toRequest = (x) => ({
    ...x,
    rpmLimit: Number(x.rpmLimit),
    rpdLimit: x.rpdLimit === '' || x.rpdLimit === null ? null : Number(x.rpdLimit),
    maxOutputTokens: Number(x.maxOutputTokens),
  })
  return (
    <Sheet title={model ? `Edit ${model.displayName}` : `Add Model to ${provider.name}`} onClose={onClose}
      footer={<SheetButtons f={f} editing={!!model} onClose={onClose} deleteLabel="Delete Model…" />}>
      <form id="sheet-form" onSubmit={(e) => { e.preventDefault(); f.save(toRequest) }}>
        <div className="list form-list">
          <label className="list-row form-row"><span className="form-row__label">Model id</span>
            <input className="mono" value={f.form.modelKey} onChange={f.set('modelKey')} placeholder="llama-3.3-70b-versatile" spellCheck="false" autoFocus /></label>
          <label className="list-row form-row"><span className="form-row__label">Shown as</span>
            <input value={f.form.displayName} onChange={f.set('displayName')} placeholder="Same as the model id" /></label>
          <label className="list-row form-row"><span className="form-row__label">Req / min</span>
            <input type="number" min="1" value={f.form.rpmLimit} onChange={f.set('rpmLimit')} /></label>
          <label className="list-row form-row"><span className="form-row__label">Req / day</span>
            <input type="number" min="1" value={f.form.rpdLimit ?? ''} onChange={f.set('rpdLimit')} placeholder="No daily cap" /></label>
          <label className="list-row form-row"><span className="form-row__label">Max tokens</span>
            <input type="number" min="16" value={f.form.maxOutputTokens} onChange={f.set('maxOutputTokens')} /></label>
          <div className="list-row form-row"><span className="form-row__label form-row__label--wide" id="m-en">Enabled</span>
            <button type="button" className="switch" role="switch" aria-checked={f.form.isEnabled} aria-labelledby="m-en" onClick={() => f.setValue('isEnabled', !f.form.isEnabled)} /></div>
          <div className="list-row form-row"><span className="form-row__label form-row__label--wide" id="m-st">Students can pick it</span>
            <button type="button" className="switch" role="switch" aria-checked={f.form.studentSelectable} aria-labelledby="m-st" onClick={() => f.setValue('studentSelectable', !f.form.studentSelectable)} /></div>
        </div>
        <h3 className="list-header list-header--gap">Used For</h3>
        <div className="role-toggles role-toggles--start" role="group" aria-label="Features this model serves">
          {roles.map((r) => (
            <Fragment key={r}>
              <button type="button" className="role-pill t" aria-pressed={f.form.roles.includes(r)} onClick={() => toggleRole(r)}>{ROLE_LABEL[r]}</button>
            </Fragment>
          ))}
        </div>
        <p className="list-footer">Limits are the provider’s free-tier limits. Check them on the provider’s console; they change often.</p>
        {f.error && <p className="form-error" role="alert">{f.error}</p>}
      </form>
    </Sheet>
  )
}

function hostOf(url) {
  try { return new URL(url).host } catch { return url }
}
