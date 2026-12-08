import { useCallback, useEffect, useMemo, useState } from 'react'
import { api, isAbort } from '../api/client.js'
import { AuthContext } from './AuthContext.js'

/** Loads the signed-in user once (GET /api/auth/me) and exposes sign-in/out helpers. */
export default function AuthProvider({ children }) {
  const [user, setUser] = useState(null)
  const [ready, setReady] = useState(false)

  useEffect(() => {
    const ctrl = new AbortController()
    api.me(ctrl.signal)
      .then((me) => { setUser(me.user); setReady(true) })
      .catch((e) => { if (!isAbort(e)) setReady(true) })
    return () => ctrl.abort()
  }, [])

  const signIn = useCallback(async (email, password, rememberMe) => {
    const me = await api.login({ email, password, rememberMe })
    setUser(me.user)
    return me.user
  }, [])

  const register = useCallback(async (form) => {
    const me = await api.register(form)
    setUser(me.user)
    return me.user
  }, [])

  const signOut = useCallback(async () => {
    await api.logout()
    setUser(null)
  }, [])

  const value = useMemo(() => ({
    user,
    ready,
    signIn,
    register,
    signOut,
    hasRole: (...roles) => !!user && roles.some((r) => user.roles.includes(r)),
  }), [user, ready, signIn, register, signOut])

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>
}
