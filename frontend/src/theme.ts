import { useCallback, useState } from 'react'

export type Theme = 'dark' | 'light'

const STORAGE_KEY = 'cf-theme'
const THEME_COLORS: Record<Theme, string> = {
  light: '#f6f3ed',
  dark: '#141715',
}

function applyThemeColor(theme: Theme): void {
  document.querySelector('meta[name="theme-color"]')?.setAttribute('content', THEME_COLORS[theme])
}

export function applyStoredTheme(): void {
  try {
    const saved = localStorage.getItem(STORAGE_KEY)
    const theme: Theme = saved === 'dark' ? 'dark' : 'light'
    document.documentElement.classList.toggle('dark', theme === 'dark')
    applyThemeColor(theme)
  } catch {
    // Storage can be unavailable (private mode); light is the default theme.
  }
}

export function useTheme(): { theme: Theme; toggleTheme: () => void } {
  const [theme, setTheme] = useState<Theme>(() =>
    document.documentElement.classList.contains('dark') ? 'dark' : 'light',
  )

  const toggleTheme = useCallback(() => {
    setTheme((current) => {
      const next: Theme = current === 'light' ? 'dark' : 'light'
      document.documentElement.classList.toggle('dark', next === 'dark')
      applyThemeColor(next)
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
