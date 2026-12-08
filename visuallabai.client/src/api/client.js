/**
 * Thin wrapper over fetch for the VisuaLab API (SRS §6.3).
 * - Errors carry the server's ProblemDetails; `message` is its user-facing title.
 * - State-changing requests send the XSRF-TOKEN cookie back as X-XSRF-TOKEN (NFR-SEC-03).
 *   If the token went stale (e.g. the session changed in another tab), refresh it once and retry.
 */
export class ApiError extends Error {
  constructor(message, status, problem) {
    super(message)
    this.status = status
    this.problem = problem
  }
}

const ANTIFORGERY_PROBLEM = 'urn:visualab:antiforgery'

function readCookie(name) {
  const hit = document.cookie.split('; ').find((c) => c.startsWith(`${name}=`))
  return hit ? decodeURIComponent(hit.slice(name.length + 1)) : null
}

let xsrfRefresh = null
/** Ensures an XSRF-TOKEN cookie exists (GET /api/auth/me issues one). */
function ensureXsrf(force = false) {
  if (!force && readCookie('XSRF-TOKEN')) return Promise.resolve()
  xsrfRefresh ??= fetch('/api/auth/me', { headers: { Accept: 'application/json' } })
    .finally(() => { xsrfRefresh = null })
  return xsrfRefresh
}

async function request(path, { body, signal, method, retried = false } = {}) {
  const verb = method ?? (body === undefined ? 'GET' : 'POST')
  const unsafe = !['GET', 'HEAD'].includes(verb)
  if (unsafe) await ensureXsrf()

  const res = await fetch(path, {
    method: verb,
    headers: {
      Accept: 'application/json',
      ...(body === undefined ? {} : { 'Content-Type': 'application/json' }),
      ...(unsafe ? { 'X-XSRF-TOKEN': readCookie('XSRF-TOKEN') ?? '' } : {}),
    },
    body: body === undefined ? undefined : JSON.stringify(body),
    signal,
  })

  if (!res.ok) {
    const error = await toError(res)
    if (unsafe && !retried && error.problem?.type === ANTIFORGERY_PROBLEM) {
      await ensureXsrf(true)
      return request(path, { body, signal, method, retried: true })
    }
    throw error
  }
  return res.status === 204 ? null : res.json()
}

async function toError(res) {
  let problem = null
  try { problem = await res.json() } catch { /* not JSON */ }
  const fallback = {
    401: 'Please sign in to continue.',
    403: 'You don’t have access to that.',
    429: 'Too many attempts. Please wait a minute and try again.',
    503: 'The service is busy. Please try again shortly.',
  }[res.status] ?? `Request failed (${res.status})`
  return new ApiError(problem?.title ?? fallback, res.status, problem)
}

/**
 * POST /api/ai/chat (GW-13): reads the Server-Sent Events stream, calling onDelta for each text piece.
 * Resolves with the answer's metadata from the final "done" event.
 */
async function streamChat(body, { onDelta, signal }, retried = false) {
  await ensureXsrf()
  const res = await fetch('/api/ai/chat', {
    method: 'POST',
    headers: {
      Accept: 'text/event-stream',
      'Content-Type': 'application/json',
      'X-XSRF-TOKEN': readCookie('XSRF-TOKEN') ?? '',
    },
    body: JSON.stringify(body),
    signal,
  })
  if (!res.ok) {
    const error = await toError(res)
    if (!retried && error.problem?.type === ANTIFORGERY_PROBLEM) {
      await ensureXsrf(true)
      return streamChat(body, { onDelta, signal }, true)
    }
    throw error
  }

  const reader = res.body.pipeThrough(new TextDecoderStream()).getReader()
  let buffer = ''
  let done = null
  for (;;) {
    const { value, done: ended } = await reader.read()
    if (ended) break
    buffer += value
    let cut
    while ((cut = buffer.indexOf('\n\n')) >= 0) {
      const raw = buffer.slice(0, cut)
      buffer = buffer.slice(cut + 2)
      const event = /^event: (.*)$/m.exec(raw)?.[1]
      const data = /^data: (.*)$/m.exec(raw)?.[1]
      if (!event || data === undefined) continue
      const payload = JSON.parse(data)
      if (event === 'delta') onDelta(payload.t)
      else if (event === 'done') done = payload
      else if (event === 'error') throw new ApiError(payload.title, 503, { type: AI_PROBLEM.unavailable, title: payload.title })
    }
  }
  if (!done) throw new ApiError('The answer was cut off. Please try again.', 503, null)
  return done
}

export const AI_PROBLEM = {
  quota: 'urn:visualab:ai-quota',
  busy: 'urn:visualab:ai-busy',
  unavailable: 'urn:visualab:ai-unavailable',
  notice: 'urn:visualab:ai-notice',
}

const seg = encodeURIComponent

export const api = {
  // catalog & visualizers
  navTree: (signal) => request('/api/nav/tree', { signal }),
  topic: (subjectSlug, topicSlug, signal) => request(`/api/topics/${seg(subjectSlug)}/${seg(topicSlug)}`, { signal }),
  steps: (topicKey, input, signal) => request(`/api/visualize/${seg(topicKey)}/steps`, { body: input, signal }),

  // auth (FR-AUTH-01)
  me: (signal) => request('/api/auth/me', { signal }),
  login: (body) => request('/api/auth/login', { body }),
  register: (body) => request('/api/auth/register', { body }),
  logout: () => request('/api/auth/logout', { method: 'POST' }),

  // sections (FR-INS-01, FR-AUTH-03)
  mySections: (signal) => request('/api/sections', { signal }),
  createSection: (body) => request('/api/sections', { body }),
  newJoinCode: (id) => request(`/api/sections/${id}/join-code`, { method: 'POST' }),
  roster: (id, signal) => request(`/api/sections/${id}/roster`, { signal }),
  joinSection: (code) => request('/api/sections/join', { body: { code } }),

  // admin (FR-ADM-03)
  users: ({ search = '', page = 1, pageSize = 50 } = {}, signal) =>
    request(`/api/admin/users?search=${seg(search)}&page=${page}&pageSize=${pageSize}`, { signal }),
  setUserRoles: (id, roles) => request(`/api/admin/users/${id}/roles`, { method: 'PUT', body: { roles } }),
  setUserActive: (id, isActive) => request(`/api/admin/users/${id}/active`, { method: 'PUT', body: { isActive } }),

  // AI tutor (AI-01, AI-02, AI-11, GW-07)
  aiStatus: (signal) => request('/api/ai/status', { signal }),
  explain: (body, signal) => request('/api/ai/explain', { body, signal }),
  chat: (body, opts) => streamChat(body, opts),
  setAiModel: (modelId) => request('/api/ai/preference', { method: 'PUT', body: { modelId } }),
  acceptAiNotice: () => request('/api/ai/notice', { method: 'POST' }),
  aiFeedback: (cacheId, helpful) => request('/api/ai/feedback', { body: { cacheId, helpful } }),

  // Settings → AI Providers (FR-ADM-04)
  aiOverview: (signal) => request('/api/admin/ai', { signal }),
  aiSaveSettings: (settings) => request('/api/admin/ai/settings', { method: 'PUT', body: settings }),
  aiCreateProvider: (body) => request('/api/admin/ai/providers', { body }),
  aiUpdateProvider: (id, body) => request(`/api/admin/ai/providers/${id}`, { method: 'PUT', body }),
  aiDeleteProvider: (id) => request(`/api/admin/ai/providers/${id}`, { method: 'DELETE' }),
  aiMoveProvider: (id, direction) => request(`/api/admin/ai/providers/${id}/move`, { body: { direction } }),
  aiTestProvider: (id) => request(`/api/admin/ai/providers/${id}/test`, { method: 'POST' }),
  aiCreateModel: (providerId, body) => request(`/api/admin/ai/providers/${providerId}/models`, { body }),
  aiUpdateModel: (id, body) => request(`/api/admin/ai/models/${id}`, { method: 'PUT', body }),
  aiDeleteModel: (id) => request(`/api/admin/ai/models/${id}`, { method: 'DELETE' }),
}

export const isAbort = (e) => e?.name === 'AbortError'

/** "K7MQ2P" → "K7M-Q2P" */
export const formatJoinCode = (code) => (code && code.length === 6 ? `${code.slice(0, 3)}-${code.slice(3)}` : code)
