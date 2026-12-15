import { describe, expect, it } from 'vitest'
import {
  CALENDAR_TYPE_LABELS,
  calendarRange,
  ruleScheduleLabel,
  weekdaysLabel,
} from '../lib/calendar'

describe('calendar UI helpers', () => {
  it('builds a 13-month range starting at the current month', () => {
    expect(calendarRange(new Date(2026, 11, 15))).toEqual({
      from: '2026-12-01',
      to: '2027-12-31',
    })
    expect(calendarRange(new Date(2026, 0, 31), 1)).toEqual({
      from: '2026-01-01',
      to: '2026-01-31',
    })
  })

  it('formats weekdays and rule schedules', () => {
    expect(weekdaysLabel([4, 2])).toBe('martes, jueves')
    expect(ruleScheduleLabel({ days: [20, 9, 25], weekdays: [] })).toBe('Días 9, 20, 25')
    expect(
      ruleScheduleLabel({ days: [9, 20, 25], weekdays: [], dayAmounts: [{ day: 9 }] }),
    ).toBe('Días 9, 20, 25 · montos por día')
    expect(ruleScheduleLabel({ days: [], weekdays: [2, 4] })).toBe('Martes, jueves')
    expect(ruleScheduleLabel({ days: [], weekdays: [] })).toBe('Sin horario')
    expect(CALENDAR_TYPE_LABELS.debt).toBe('Cuota de deuda')
    expect(CALENDAR_TYPE_LABELS.cardCutoff).toBe('Corte tarjeta')
  })
})
