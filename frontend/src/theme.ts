import { useCallback, useState } from 'react'

export type Theme = 'dark' | 'light'

const STORAGE_KEY = 'cf-theme'

export function applyStoredTheme(): void {
  try {
    const saved = localStorage.getItem(STORAGE_KEY)
    document.documentElement.classList.toggle('light', saved === 'light')
  } catch {
    // Storage can be unavailable (private mode); the default theme is used.
  }
}

export function useTheme(): { theme: Theme; toggleTheme: () => void } {
  const [theme, setTheme] = useState<Theme>(() =>
    document.documentElement.classList.contains('light') ? 'light' : 'dark',
  )

  const toggleTheme = useCallback(() => {
    setTheme((current) => {
      const next: Theme = current === 'light' ? 'dark' : 'light'
      document.documentElement.classList.toggle('light', next === 'light')
      try {
        localStorage.setItem(STORAGE_KEY, next)
      } catch {
        // Ignore storage errors.
      }
      return next
    })
  }, [])

  return { theme, toggleTheme }
}
