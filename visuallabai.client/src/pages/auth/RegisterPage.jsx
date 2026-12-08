import { useEffect, useState } from 'react'
import { Link, useNavigate, useSearchParams } from 'react-router'
import { safeReturnUrl, useAuth } from '../../auth/AuthContext.js'

const EMPTY = { fullName: '', email: '', studentNo: '', password: '', joinCode: '' }

/** Registration with the RA 10173 privacy notice (NFR-PRV-01) and an optional class join code (FR-AUTH-03). */
export default function RegisterPage() {
  const { register } = useAuth()
  const navigate = useNavigate()
  const [search] = useSearchParams()
  const returnUrl = safeReturnUrl(search.get('returnUrl'))
  const [form, setForm] = useState({ ...EMPTY, joinCode: search.get('code') ?? '' })
  const [accept, setAccept] = useState(false)
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)

  useEffect(() => { document.title = 'Create Account · VisuaLab AI' }, [])

  const set = (k) => (e) => setForm((f) => ({ ...f, [k]: e.target.value }))
  const passwordOk = form.password.length >= 8 && /\d/.test(form.password) && /[a-z]/.test(form.password)
  const canSubmit = form.fullName.trim().length >= 2 && form.email.includes('@') && passwordOk && accept && !busy

  const submit = async (e) => {
    e.preventDefault()
    setBusy(true)
    setError('')
    try {
      await register({
        fullName: form.fullName,
        email: form.email,
        password: form.password,
        studentNo: form.studentNo || null,
        joinCode: form.joinCode || null,
        acceptPrivacy: accept,
      })
      navigate(form.joinCode ? '/classes' : returnUrl, { replace: true })
    } catch (err) {
      setError(err.message)
      setBusy(false)
    }
  }

  return (
    <>
      <h1 className="large-title">Create Account</h1>
      <p className="page-subtitle auth-lead">Instructors: create a student account, then ask your administrator to add the Instructor role.</p>
      <form onSubmit={submit} className="auth-form" noValidate>
        <div className="list form-list">
          <label className="list-row form-row">
            <span className="form-row__label">Name</span>
            <input autoComplete="name" required value={form.fullName} onChange={set('fullName')} placeholder="Full name" />
          </label>
          <label className="list-row form-row">
            <span className="form-row__label">Email</span>
            <input type="email" autoComplete="email" required value={form.email} onChange={set('email')} placeholder="you@school.edu.ph" />
          </label>
          <label className="list-row form-row">
            <span className="form-row__label">Student No.</span>
            <input value={form.studentNo} onChange={set('studentNo')} placeholder="Optional" />
          </label>
          <label className="list-row form-row">
            <span className="form-row__label">Password</span>
            <input type="password" autoComplete="new-password" required value={form.password} onChange={set('password')}
              placeholder="8+ characters" aria-describedby="pw-help" />
          </label>
        </div>
        <p className="list-footer" id="pw-help">
          At least 8 characters with a lowercase letter and a number.
          {form.password && !passwordOk && <span className="form-hint-bad"> Not there yet.</span>}
        </p>

        <div className="list form-list">
          <label className="list-row form-row">
            <span className="form-row__label">Class Code</span>
            <input value={form.joinCode} onChange={set('joinCode')} placeholder="Optional, e.g. K7M-Q2P"
              className="mono" autoCapitalize="characters" spellCheck="false" />
          </label>
        </div>
        <p className="list-footer">Your instructor gives you this code. You can also join a class later.</p>

        <section className="privacy-notice" aria-labelledby="privacy-h">
          <h2 id="privacy-h">Privacy notice</h2>
          <p>
            VisuaLab AI keeps only your name, email, optional student number and class sections, to run your account
            and show your progress to your instructors. Questions you ask the AI tutor are processed by third-party AI
            services under their terms; your name, email and student number are never included. You may ask your
            administrator to see, correct or delete your data (Data Privacy Act of 2012, RA 10173).
          </p>
          <label className="checkbox-row">
            <input type="checkbox" checked={accept} onChange={(e) => setAccept(e.target.checked)} />
            <span>I have read and accept this notice.</span>
          </label>
        </section>

        {error && <p className="form-error" role="alert">{error}</p>}
        <button type="submit" className="btn-filled btn-block" disabled={!canSubmit}>
          {busy ? 'Creating Account…' : 'Create Account'}
        </button>
      </form>
      <p className="auth-switch">Already have an account? <Link to={`/login${search.toString() ? `?${search}` : ''}`}>Sign in</Link></p>
    </>
  )
}
