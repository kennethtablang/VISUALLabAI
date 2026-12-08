import { createContext, useContext } from 'react'

/** { user, ready, signIn, register, signOut, hasRole } — see AuthProvider. */
export const AuthContext = createContext(null)

export function useAuth() {
  const ctx = useContext(AuthContext)
  if (!ctx) throw new Error('useAuth must be used inside <AuthProvider>.')
  return ctx
}

export const ROLES = { Student: 'Student', Instructor: 'Instructor', Administrator: 'Administrator' }

/** Only same-site paths are allowed as a post-login destination (no open redirects). */
export function safeReturnUrl(value) {
  return typeof value === 'string' && value.startsWith('/') && !value.startsWith('//') ? value : '/'
}
