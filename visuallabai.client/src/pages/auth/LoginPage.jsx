import { useEffect, useState } from 'react'
import { Link, useNavigate, useSearchParams } from 'react-router'
import { safeReturnUrl, useAuth } from '../../auth/AuthContext.js'

export default function LoginPage() {
  const { signIn } = useAuth()
  const navigate = useNavigate()
  const [search] = useSearchParams()
  const returnUrl = safeReturnUrl(search.get('returnUrl'))
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const [remember, setRemember] = useState(false)
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)

  useEffect(() => { document.title = 'Sign In · VisuaLab AI' }, [])

  const submit = async (e) => {
    e.preventDefault()
    setBusy(true)
    setError('')
    try {
      await signIn(email, password, remember)
      navigate(returnUrl, { replace: true })
    } catch (err) {
      setError(err.message)
      setBusy(false)
    }
  }

  return (
    <>
      <h1 className="large-title">Sign In</h1>
      <p className="page-subtitle auth-lead">Use your school email to continue where you left off.</p>
      <form onSubmit={submit} className="auth-form" noValidate>
        <div className="list form-list">
          <label className="list-row form-row">
            <span className="form-row__label">Email</span>
            <input type="email" autoComplete="username" required value={email} onChange={(e) => setEmail(e.target.value)}
              placeholder="you@school.edu.ph" />
          </label>
          <label className="list-row form-row">
            <span className="form-row__label">Password</span>
            <input type="password" autoComplete="current-password" required value={password}
              onChange={(e) => setPassword(e.target.value)} placeholder="Required" />
          </label>
          <div className="list-row form-row">
            <span className="form-row__label form-row__label--wide" id="remember-label">Keep me signed in</span>
            <button type="button" className="switch" role="switch" aria-checked={remember} aria-labelledby="remember-label"
              onClick={() => setRemember((r) => !r)} />
          </div>
        </div>
        <p className="list-footer">Don’t use “Keep me signed in” on shared lab computers.</p>
        {error && <p className="form-error" role="alert">{error}</p>}
        <button type="submit" className="btn-filled btn-block" disabled={busy || !email || !password}>
          {busy ? 'Signing In…' : 'Sign In'}
        </button>
      </form>
      <p className="auth-switch">New here? <Link to={`/register${search.toString() ? `?${search}` : ''}`}>Create an account</Link></p>
    </>
  )
}
