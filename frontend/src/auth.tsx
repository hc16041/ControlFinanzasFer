import { createContext, useCallback, useContext, useEffect, useMemo, useState, type ReactNode } from 'react'
import { ApiError, api } from './api/client'

interface AuthUser {
  email: string
}

type AuthStatus = 'loading' | 'authenticated' | 'anonymous' | 'offline'

interface AuthContextValue {
  user: AuthUser | null
  status: AuthStatus
  login: (email: string, password: string) => Promise<void>
  logout: () => Promise<void>
  retry: () => void
}

const AuthContext = createContext<AuthContextValue | null>(null)

export function AuthProvider({ children }: { children: ReactNode }) {
  const [user, setUser] = useState<AuthUser | null>(null)
  const [status, setStatus] = useState<AuthStatus>('loading')
  const [retryKey, setRetryKey] = useState(0)

  useEffect(() => {
    let cancelled = false
    api
      .me()
      .then((me) => {
        if (!cancelled) {
          setUser(me)
          setStatus('authenticated')
        }
      })
      .catch((error) => {
        if (cancelled) return
        if (error instanceof ApiError && error.code === 'NETWORK_ERROR') {
          setStatus('offline')
        } else {
          setUser(null)
          setStatus('anonymous')
        }
      })

    const onUnauthorized = () => {
      setUser(null)
      setStatus('anonymous')
    }
    window.addEventListener('cf:unauthorized', onUnauthorized)
    return () => {
      cancelled = true
      window.removeEventListener('cf:unauthorized', onUnauthorized)
    }
  }, [retryKey])

  useEffect(() => {
    if (status !== 'offline') return
    const onOnline = () => {
      setStatus('loading')
      setRetryKey((value) => value + 1)
    }
    window.addEventListener('online', onOnline)
    return () => window.removeEventListener('online', onOnline)
  }, [status])

  const retry = useCallback(() => {
    setStatus('loading')
    setRetryKey((value) => value + 1)
  }, [])

  const login = useCallback(async (email: string, password: string) => {
    const me = await api.login(email, password)
    setUser(me)
    setStatus('authenticated')
  }, [])

  const logout = useCallback(async () => {
    try {
      await api.logout()
    } catch {
      // The local session is cleared even if the server call fails.
    } finally {
      setUser(null)
      setStatus('anonymous')
    }
  }, [])

  const value = useMemo(
    () => ({ user, status, login, logout, retry }),
    [user, status, login, logout, retry],
  )
  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>
}

export function useAuth(): AuthContextValue {
  const context = useContext(AuthContext)
  if (!context) {
    throw new Error('useAuth must be used within AuthProvider')
  }
  return context
}
