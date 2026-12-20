import { parseIsoDate } from './format'

export type PurchaseCategory =
  | 'online'
  | 'gasolina_uno'
  | 'gasolina_otras'
  | 'supermercado'
  | 'restaurantes'
  | 'servicios'
  | 'electronica'
  | 'otros'

export type CardId =
  | 'niu'
  | 'emma'
  | 'bac'
  | 'uno'
  | 'one'
  | 'agricola_platinum'
  | 'agricola_gold'

export type LimitedCardId = 'niu' | 'bac' | 'emma'

export interface CapState {
  niu: number
  bac: number
  emma: number
}

export const CAP_LIMITS: Record<LimitedCardId, number> = {
  niu: 35,
  bac: 35,
  emma: 20,
}

export const CARD_NAMES: Record<CardId, string> = {
  niu: 'Niu de crédito',
  emma: 'Emma Credicomer',
  bac: 'BAC Economía Gold',
  uno: 'UNO Cuscatlán',
  one: 'One Atlántida',
  agricola_platinum: 'Banco Agrícola Platinum (Visa)',
  agricola_gold: 'Banco Agrícola Gold',
}

export const PURCHASE_CATEGORIES: { value: PurchaseCategory; label: string }[] = [
  { value: 'online', label: 'Online (Amazon, Temu, AliExpress, Shein, eBay)' },
  { value: 'gasolina_uno', label: 'Gasolina (Gasolineras UNO)' },
  { value: 'gasolina_otras', label: 'Gasolina (Puma u otras)' },
  { value: 'supermercado', label: 'Supermercado' },
  { value: 'restaurantes', label: 'Restaurantes, comida rápida y cafés' },
  { value: 'servicios', label: 'Servicios básicos (luz, internet, agua)' },
  { value: 'electronica', label: 'Electrónica cara o artículos frágiles' },
  { value: 'otros', label: 'Otros comercios (General)' },
]

export interface CardCatalogItem {
  id: CardId
  name: string
  cashbackLimit: number | null
  rules: string
}

export const CARD_CATALOG: CardCatalogItem[] = [
  {
    id: 'niu',
    name: CARD_NAMES.niu,
    cashbackLimit: 35,
    rules:
      '5% de cashback en compras de $10 o más (online y restaurantes/cafés); 10% en Gasolineras UNO el día 20. Tope $35.00 al mes ($700 en compras).',
  },
  {
    id: 'emma',
    name: CARD_NAMES.emma,
    cashbackLimit: 20,
    rules:
      '2% de cashback general (tope $20.00/mes = $1,000 en compras). Día 20: 20% en supermercados. Día 25: 25% en Puma con tope $10.00 (punto óptimo $40.00; reportar en credicomer.com.sv).',
  },
  {
    id: 'bac',
    name: CARD_NAMES.bac,
    cashbackLimit: 35,
    rules:
      '5% de CashBAC en supermercados; 3% en gasolina y servicios básicos con cargo automático. Tope $35.00 al mes ($700 en compras al 5%).',
  },
  {
    id: 'uno',
    name: CARD_NAMES.uno,
    cashbackLimit: null,
    rules: '6% de descuento inmediato en Gasolineras UNO pagando en POS Cuscatlán.',
  },
  {
    id: 'one',
    name: CARD_NAMES.one,
    cashbackLimit: null,
    rules: '1.5% de cashback general sin restricciones de comercio ni monto mínimo; tarjeta comodín.',
  },
  {
    id: 'agricola_platinum',
    name: CARD_NAMES.agricola_platinum,
    cashbackLimit: null,
    rules:
      'Prioriza seguros Visa: garantía extendida (hasta 1 año extra), protección de compra (180 días) y protección de precio (30 días).',
  },
  {
    id: 'agricola_gold',
    name: CARD_NAMES.agricola_gold,
    cashbackLimit: null,
    rules: 'Tarjeta de puntos en reserva; úsala solo para compras que necesiten promociones puntuales del banco.',
  },
]

export interface CardSuggestion {
  cardId: CardId
  name: string
  returnRate: number
  savings: number
  note: string
  countsTowardCap: boolean
  capAmount: number
  capped: boolean
}

export type GoldenDayRule = 'day20_supermercado' | 'day20_gasolina_uno' | 'day25_gasolina_otras'

export interface PurchaseRecommendation {
  primary: CardSuggestion
  backup: CardSuggestion | null
  goldenDay: GoldenDayRule | null
}

export interface RecommendationInput {
  category: PurchaseCategory
  amount: number
  date: string
  isAutoCharge?: boolean
  caps: CapState
}

export interface GoldenDayPromo {
  cardName: string
  description: string
}

export interface GoldenDayInfo {
  active: boolean
  day: number
  nextDay: 20 | 25
  daysUntilNext: number
  promos: GoldenDayPromo[]
}

const DAY20_PROMOS: GoldenDayPromo[] = [
  { cardName: CARD_NAMES.emma, description: '20% de descuento en supermercados.' },
  { cardName: CARD_NAMES.niu, description: '10% de cashback en Gasolineras UNO.' },
]

const DAY25_PROMOS: GoldenDayPromo[] = [
  {
    cardName: CARD_NAMES.emma,
    description:
      '25% de descuento en Gasolineras Puma (tope máximo $10.00; punto óptimo de carga $40.00). Reportar en credicomer.com.sv.',
  },
]

export function getGoldenDayInfo(dateIso: string): GoldenDayInfo {
  const date = parseIsoDate(dateIso)
  const day = date.getDate()
  const daysInMonth = new Date(date.getFullYear(), date.getMonth() + 1, 0).getDate()

  if (day === 20) {
    return { active: true, day, nextDay: 20, daysUntilNext: 0, promos: DAY20_PROMOS }
  }
  if (day === 25) {
    return { active: true, day, nextDay: 25, daysUntilNext: 0, promos: DAY25_PROMOS }
  }
  if (day < 20) {
    return { active: false, day, nextDay: 20, daysUntilNext: 20 - day, promos: [] }
  }
  if (day < 25) {
    return { active: false, day, nextDay: 25, daysUntilNext: 25 - day, promos: [] }
  }
  return { active: false, day, nextDay: 20, daysUntilNext: daysInMonth - day + 20, promos: [] }
}

function roundMoney(value: number): number {
  return Math.round((value + Number.EPSILON) * 100) / 100
}

function appendNote(base: string, extra: string): string {
  return base.trim().length > 0 ? `${base} ${extra}` : extra
}

function hasLimit(cardId: CardId): cardId is LimitedCardId {
  return cardId === 'niu' || cardId === 'bac' || cardId === 'emma'
}

function isTopped(cardId: LimitedCardId, caps: CapState): boolean {
  return caps[cardId] >= CAP_LIMITS[cardId] - 0.000001
}

export function recommendPurchase(input: RecommendationInput): PurchaseRecommendation {
  const { category, date, caps, isAutoCharge = false } = input
  const amount = Number.isFinite(input.amount) && input.amount > 0 ? input.amount : 0
  const day = parseIsoDate(date).getDate()

  const fixed = (cardId: CardId, rate: number, note: string): CardSuggestion => ({
    cardId,
    name: CARD_NAMES[cardId],
    returnRate: rate,
    savings: roundMoney((amount * rate) / 100),
    note,
    countsTowardCap: false,
    capAmount: 0,
    capped: false,
  })

  const cashback = (
    cardId: LimitedCardId,
    rate: number,
    note: string,
    countsTowardCap = true,
  ): CardSuggestion => {
    const raw = roundMoney((amount * rate) / 100)
    const track = countsTowardCap
    let savings = raw
    let capped = false
    let finalNote = note

    if (track) {
      const remaining = roundMoney(Math.max(0, CAP_LIMITS[cardId] - caps[cardId]))
      if (remaining <= 0) {
        savings = 0
        capped = raw > 0
        finalNote = appendNote(finalNote, `Tope mensual de ${CARD_NAMES[cardId]} alcanzado.`)
      } else if (raw > remaining) {
        savings = remaining
        capped = true
        finalNote = appendNote(
          finalNote,
          `Tope mensual de ${CARD_NAMES[cardId]}: solo quedan $${remaining.toFixed(2)} de retorno.`,
        )
      }
    }

    return {
      cardId,
      name: CARD_NAMES[cardId],
      returnRate: rate,
      savings: roundMoney(savings),
      note: finalNote,
      countsTowardCap: track,
      capAmount: track ? roundMoney(savings) : 0,
      capped,
    }
  }

  const niu = (rate: number, note: string) => cashback('niu', rate, note)
  const emma = (note = '2% de cashback general.') => cashback('emma', 2, note)
  const bac = (rate: number, note: string) => cashback('bac', rate, note)
  const uno = () => fixed('uno', 6, '6% de descuento inmediato pagando en POS Cuscatlán.')
  const one = () =>
    fixed('one', 1.5, '1.5% de cashback general, sin topes ni monto mínimo.')

  const generalPair = (): [CardSuggestion, CardSuggestion | null] =>
    isTopped('emma', caps) ? [one(), null] : [emma(), one()]

  const generalBackup = (): CardSuggestion => (isTopped('emma', caps) ? one() : emma())

  if (day === 20 && category === 'supermercado') {
    const primary = fixed('emma', 20, '20% de descuento en supermercados el día 20.')
    const backup = bac(5, '5% de CashBAC en supermercados.')
    return { primary, backup, goldenDay: 'day20_supermercado' }
  }

  if (day === 20 && category === 'gasolina_uno') {
    const primary = niu(10, 'Día 20: 10% de cashback en Gasolineras UNO.')
    const backup = uno()
    return { primary, backup, goldenDay: 'day20_gasolina_uno' }
  }

  if (day === 25 && category === 'gasolina_otras') {
    const raw = roundMoney((amount * 25) / 100)
    const savings = Math.min(raw, 10)
    const note =
      amount > 40
        ? 'Punto óptimo de carga: $40.00 para maximizar el 25%. Reportar en credicomer.com.sv.'
        : '25% de descuento en Gasolineras Puma el día 25. Recuerda reportar la compra en credicomer.com.sv.'
    const primary: CardSuggestion = {
      cardId: 'emma',
      name: CARD_NAMES.emma,
      returnRate: 25,
      savings: roundMoney(savings),
      note,
      countsTowardCap: false,
      capAmount: 0,
      capped: raw > 10,
    }
    const backup = bac(3, '3% de CashBAC en gasolina.')
    return { primary, backup, goldenDay: 'day25_gasolina_otras' }
  }

  switch (category) {
    case 'online':
    case 'restaurantes': {
      if (amount >= 10 && !isTopped('niu', caps)) {
        const primary = niu(5, '5% de cashback en compras de $10 o más.')
        const backup = generalBackup()
        return { primary, backup, goldenDay: null }
      }

      const [fallbackPrimary, backup] = generalPair()
      let note = fallbackPrimary.note
      if (amount < 10) {
        note = appendNote('No aplica en Niu por ser menor a $10.', note)
      } else {
        note = appendNote('Tope mensual de Niu de crédito alcanzado.', note)
      }
      return {
        primary: { ...fallbackPrimary, note },
        backup,
        goldenDay: null,
      }
    }

    case 'gasolina_uno': {
      const primary = uno()
      const backup = bac(3, '3% de CashBAC en gasolina.')
      return { primary, backup, goldenDay: null }
    }

    case 'gasolina_otras': {
      if (!isTopped('bac', caps)) {
        const primary = bac(3, '3% de CashBAC en gasolina.')
        const backup = generalBackup()
        return { primary, backup, goldenDay: null }
      }
      const [primary, backup] = generalPair()
      return { primary, backup, goldenDay: null }
    }

    case 'supermercado': {
      if (!isTopped('bac', caps)) {
        const primary = bac(5, '5% de CashBAC en supermercados.')
        const backup = generalBackup()
        return { primary, backup, goldenDay: null }
      }
      const [primary, backup] = generalPair()
      return { primary, backup, goldenDay: null }
    }

    case 'servicios': {
      if (isAutoCharge) {
        if (!isTopped('bac', caps)) {
          const primary = bac(3, '3% de CashBAC en servicios básicos con cargo automático.')
          const backup = generalBackup()
          return { primary, backup, goldenDay: null }
        }
        const [primary, backup] = generalPair()
        return { primary, backup, goldenDay: null }
      }
      const [primary, backup] = generalPair()
      const note = appendNote(
        'El 3% de BAC Economía Gold solo aplica con cargo automático.',
        primary.note,
      )
      return { primary: { ...primary, note }, backup, goldenDay: null }
    }

    case 'electronica': {
      const primary = fixed(
        'agricola_platinum',
        0,
        'Prioriza los seguros Visa: garantía extendida (hasta 1 año extra), protección de compra (180 días) y protección de precio (30 días).',
      )
      const backup = niu(5, '5% de cashback con Niu de crédito.')
      return { primary, backup, goldenDay: null }
    }

    case 'otros': {
      const [primary, backup] = generalPair()
      return { primary, backup, goldenDay: null }
    }
  }
}

export function capStateFromApi(
  caps: { cardId: string; accumulated: number }[] | undefined,
): CapState {
  const state: CapState = { niu: 0, bac: 0, emma: 0 }
  if (!caps) return state
  for (const cap of caps) {
    if (hasLimit(cap.cardId as CardId)) {
      state[cap.cardId as LimitedCardId] = cap.accumulated
    }
  }
  return state
}
