import { describe, expect, it } from 'vitest'
import {
  CAP_LIMITS,
  CARD_CATALOG,
  PURCHASE_CATEGORIES,
  getGoldenDayInfo,
  recommendPurchase,
  type CapState,
} from '../lib/cardOptimizer'

const noCaps: CapState = { niu: 0, bac: 0, emma: 0 }

function caps(partial: Partial<CapState>): CapState {
  return { ...noCaps, ...partial }
}

describe('cardOptimizer', () => {
  it('expone las 8 categorías y las 7 tarjetas del catálogo', () => {
    expect(PURCHASE_CATEGORIES).toHaveLength(8)
    expect(PURCHASE_CATEGORIES.map((item) => item.label)).toEqual([
      'Online (Amazon, Temu, AliExpress, Shein, eBay)',
      'Gasolina (Gasolineras UNO)',
      'Gasolina (Puma u otras)',
      'Supermercado',
      'Restaurantes, comida rápida y cafés',
      'Servicios básicos (luz, internet, agua)',
      'Electrónica cara o artículos frágiles',
      'Otros comercios (General)',
    ])
    expect(CARD_CATALOG).toHaveLength(7)
    expect(CAP_LIMITS).toEqual({ niu: 35, bac: 35, emma: 20 })
  })

  it('día 20 en supermercado recomienda Emma 20% y BAC 5% de respaldo', () => {
    const result = recommendPurchase({
      category: 'supermercado',
      amount: 50,
      date: '2026-12-20',
      caps: noCaps,
    })

    expect(result.primary.cardId).toBe('emma')
    expect(result.primary.returnRate).toBe(20)
    expect(result.primary.savings).toBe(10)
    expect(result.primary.countsTowardCap).toBe(false)
    expect(result.primary.capAmount).toBe(0)
    expect(result.backup?.cardId).toBe('bac')
    expect(result.backup?.returnRate).toBe(5)
    expect(result.backup?.savings).toBe(2.5)
  })

  it('día 20 en Gasolina UNO recomienda Niu 10% y UNO Cuscatlán 6%', () => {
    const result = recommendPurchase({
      category: 'gasolina_uno',
      amount: 40,
      date: '2026-12-20',
      caps: noCaps,
    })

    expect(result.primary.cardId).toBe('niu')
    expect(result.primary.returnRate).toBe(10)
    expect(result.primary.savings).toBe(4)
    expect(result.primary.countsTowardCap).toBe(true)
    expect(result.backup?.cardId).toBe('uno')
    expect(result.backup?.returnRate).toBe(6)
    expect(result.backup?.savings).toBe(2.4)
  })

  it('día 25 en Puma aplica 25% con tope de $10 y nota de punto óptimo si supera $40', () => {
    const result = recommendPurchase({
      category: 'gasolina_otras',
      amount: 50,
      date: '2026-12-25',
      caps: noCaps,
    })

    expect(result.primary.cardId).toBe('emma')
    expect(result.primary.returnRate).toBe(25)
    expect(result.primary.savings).toBe(10)
    expect(result.primary.note).toContain(
      'Punto óptimo de carga: $40.00 para maximizar el 25%. Reportar en credicomer.com.sv.',
    )
    expect(result.backup?.cardId).toBe('bac')
    expect(result.backup?.returnRate).toBe(3)

    const underLimit = recommendPurchase({
      category: 'gasolina_otras',
      amount: 30,
      date: '2026-12-25',
      caps: noCaps,
    })
    expect(underLimit.primary.savings).toBe(7.5)
    expect(underLimit.primary.note).toContain('credicomer.com.sv')
  })

  it('Online respeta el mínimo de $10 y los topes de Niu y Emma', () => {
    const small = recommendPurchase({
      category: 'online',
      amount: 9,
      date: '2026-12-10',
      caps: noCaps,
    })
    expect(small.primary.cardId).toBe('emma')
    expect(small.primary.returnRate).toBe(2)
    expect(small.primary.note).toContain('No aplica en Niu por ser menor a $10')

    const normal = recommendPurchase({
      category: 'online',
      amount: 100,
      date: '2026-12-10',
      caps: noCaps,
    })
    expect(normal.primary.cardId).toBe('niu')
    expect(normal.primary.savings).toBe(5)
    expect(normal.backup?.cardId).toBe('emma')

    const niuTopado = recommendPurchase({
      category: 'online',
      amount: 100,
      date: '2026-12-10',
      caps: caps({ niu: 35 }),
    })
    expect(niuTopado.primary.cardId).toBe('emma')
    expect(niuTopado.backup?.cardId).toBe('one')

    const ambasTopadas = recommendPurchase({
      category: 'online',
      amount: 100,
      date: '2026-12-10',
      caps: caps({ niu: 35, emma: 20 }),
    })
    expect(ambasTopadas.primary.cardId).toBe('one')
    expect(ambasTopadas.primary.returnRate).toBe(1.5)
    expect(ambasTopadas.backup).toBeNull()
  })

  it('limita el ahorro estimado al cashback restante del tope mensual', () => {
    const result = recommendPurchase({
      category: 'online',
      amount: 100,
      date: '2026-12-10',
      caps: caps({ niu: 34 }),
    })

    expect(result.primary.cardId).toBe('niu')
    expect(result.primary.savings).toBe(1)
    expect(result.primary.capAmount).toBe(1)
    expect(result.primary.note).toContain('Tope mensual de Niu de crédito')
  })

  it('Gasolina UNO normal recomienda UNO Cuscatlán 6% con BAC 3% de respaldo', () => {
    const result = recommendPurchase({
      category: 'gasolina_uno',
      amount: 100,
      date: '2026-12-10',
      caps: noCaps,
    })

    expect(result.primary.cardId).toBe('uno')
    expect(result.primary.returnRate).toBe(6)
    expect(result.primary.savings).toBe(6)
    expect(result.backup?.cardId).toBe('bac')
    expect(result.backup?.returnRate).toBe(3)
  })

  it('Gasolina Puma normal recomienda BAC 3% y respaldo Emma u One según tope', () => {
    const normal = recommendPurchase({
      category: 'gasolina_otras',
      amount: 100,
      date: '2026-12-10',
      caps: noCaps,
    })
    expect(normal.primary.cardId).toBe('bac')
    expect(normal.primary.returnRate).toBe(3)
    expect(normal.backup?.cardId).toBe('emma')

    const emmaTopada = recommendPurchase({
      category: 'gasolina_otras',
      amount: 100,
      date: '2026-12-10',
      caps: caps({ emma: 20 }),
    })
    expect(emmaTopada.primary.cardId).toBe('bac')
    expect(emmaTopada.backup?.cardId).toBe('one')
  })

  it('Supermercado normal usa BAC 5% y cae a Emma u One cuando se topa', () => {
    const normal = recommendPurchase({
      category: 'supermercado',
      amount: 100,
      date: '2026-12-10',
      caps: noCaps,
    })
    expect(normal.primary.cardId).toBe('bac')
    expect(normal.primary.returnRate).toBe(5)
    expect(normal.primary.savings).toBe(5)
    expect(normal.backup?.cardId).toBe('emma')

    const bacTopado = recommendPurchase({
      category: 'supermercado',
      amount: 100,
      date: '2026-12-10',
      caps: caps({ bac: 35 }),
    })
    expect(bacTopado.primary.cardId).toBe('emma')
    expect(bacTopado.backup?.cardId).toBe('one')

    const ambosTopados = recommendPurchase({
      category: 'supermercado',
      amount: 100,
      date: '2026-12-10',
      caps: caps({ bac: 35, emma: 20 }),
    })
    expect(ambosTopados.primary.cardId).toBe('one')
    expect(ambosTopados.backup).toBeNull()
  })

  it('Restaurantes exige $10 para Niu y avisa cuando no aplica', () => {
    const small = recommendPurchase({
      category: 'restaurantes',
      amount: 8,
      date: '2026-12-10',
      caps: noCaps,
    })
    expect(small.primary.cardId).toBe('emma')
    expect(small.primary.note).toContain('No aplica en Niu por ser menor a $10')

    const normal = recommendPurchase({
      category: 'restaurantes',
      amount: 20,
      date: '2026-12-10',
      caps: noCaps,
    })
    expect(normal.primary.cardId).toBe('niu')
    expect(normal.primary.savings).toBe(1)
  })

  it('Servicios Básicos usa BAC 3% solo con cargo automático', () => {
    const auto = recommendPurchase({
      category: 'servicios',
      amount: 100,
      date: '2026-12-10',
      isAutoCharge: true,
      caps: noCaps,
    })
    expect(auto.primary.cardId).toBe('bac')
    expect(auto.primary.returnRate).toBe(3)
    expect(auto.primary.savings).toBe(3)

    const manual = recommendPurchase({
      category: 'servicios',
      amount: 100,
      date: '2026-12-10',
      isAutoCharge: false,
      caps: noCaps,
    })
    expect(manual.primary.cardId).toBe('emma')
    expect(manual.primary.returnRate).toBe(2)
    expect(manual.primary.note).toContain('cargo automático')
  })

  it('Electrónica prioriza Agrícola Platinum por seguros y deja Niu 5% de respaldo', () => {
    const result = recommendPurchase({
      category: 'electronica',
      amount: 500,
      date: '2026-12-10',
      caps: noCaps,
    })

    expect(result.primary.cardId).toBe('agricola_platinum')
    expect(result.primary.returnRate).toBe(0)
    expect(result.primary.note).toContain('garantía extendida')
    expect(result.primary.note).toContain('protección de compra')
    expect(result.primary.note).toContain('protección de precio')
    expect(result.backup?.cardId).toBe('niu')
    expect(result.backup?.returnRate).toBe(5)
    expect(result.backup?.savings).toBe(25)
  })

  it('Otros Comercios usa Emma 2% y cae a One 1.5% si Emma está topada', () => {
    const normal = recommendPurchase({
      category: 'otros',
      amount: 100,
      date: '2026-12-10',
      caps: noCaps,
    })
    expect(normal.primary.cardId).toBe('emma')
    expect(normal.primary.returnRate).toBe(2)
    expect(normal.backup?.cardId).toBe('one')

    const emmaTopada = recommendPurchase({
      category: 'otros',
      amount: 100,
      date: '2026-12-10',
      caps: caps({ emma: 20 }),
    })
    expect(emmaTopada.primary.cardId).toBe('one')
    expect(emmaTopada.primary.returnRate).toBe(1.5)
    expect(emmaTopada.backup).toBeNull()
  })

  it('getGoldenDayInfo informa promociones activas y cuenta regresiva al próximo día 20 o 25', () => {
    const day20 = getGoldenDayInfo('2026-12-20')
    expect(day20.active).toBe(true)
    expect(day20.day).toBe(20)
    expect(day20.promos).toHaveLength(2)
    expect(day20.promos.map((promo) => promo.description).join(' ')).toContain('20%')
    expect(day20.promos.map((promo) => promo.description).join(' ')).toContain('10%')

    const day25 = getGoldenDayInfo('2026-12-25')
    expect(day25.active).toBe(true)
    expect(day25.day).toBe(25)
    expect(day25.promos).toHaveLength(1)
    expect(day25.promos[0].description).toContain('25%')
    expect(day25.promos[0].description).toContain('$10')
    expect(day25.promos[0].description).toContain('credicomer.com.sv')

    const before20 = getGoldenDayInfo('2026-12-18')
    expect(before20.active).toBe(false)
    expect(before20.nextDay).toBe(20)
    expect(before20.daysUntilNext).toBe(2)

    const between = getGoldenDayInfo('2026-12-22')
    expect(between.active).toBe(false)
    expect(between.nextDay).toBe(25)
    expect(between.daysUntilNext).toBe(3)

    const after25 = getGoldenDayInfo('2026-12-26')
    expect(after25.active).toBe(false)
    expect(after25.nextDay).toBe(20)
    expect(after25.daysUntilNext).toBe(25)
  })
})
