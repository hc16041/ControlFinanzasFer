import { addMonths } from '../lib/format'

interface MonthNavProps {
  month: string
  onChange: (month: string) => void
}

export function MonthNav({ month, onChange }: MonthNavProps) {
  return (
    <div className="month-nav">
      <button
        type="button"
        className="icon-btn"
        aria-label="Mes anterior"
        onClick={() => onChange(addMonths(month, -1))}
      >
        ‹
      </button>
      <input
        className="month-input"
        type="month"
        aria-label="Mes"
        value={month}
        onChange={(event) => {
          if (event.target.value) {
            onChange(event.target.value)
          }
        }}
      />
      <button
        type="button"
        className="icon-btn"
        aria-label="Mes siguiente"
        onClick={() => onChange(addMonths(month, 1))}
      >
        ›
      </button>
    </div>
  )
}
