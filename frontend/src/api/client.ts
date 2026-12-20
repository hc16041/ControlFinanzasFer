export class ApiError extends Error {
  code: string
  status: number

  constructor(message: string, code: string, status: number) {
    super(message)
    this.name = 'ApiError'
    this.code = code
    this.status = status
  }
}

export type AccountType = 'cash' | 'bank' | 'card' | 'savings'
export type CategoryKind = 'expense' | 'income'
export type TransactionType = 'expense' | 'income' | 'transfer' | 'adjustment' | 'savings'

export interface Account {
  id: string
  name: string
  type: AccountType
  balance: number
  creditLimit: number | null
  cutoffDay: number | null
  dueDay: number | null
  isArchived: boolean
  debt: number | null
  availableCredit: number | null
  nextCutoffDate: string | null
  nextDueDate: string | null
}

export interface Category {
  id: string
  name: string
  kind: CategoryKind
  isArchived: boolean
}

export interface Transaction {
  id: string
  type: TransactionType
  amount: number
  date: string
  fromAccountId: string | null
  fromAccountName: string | null
  toAccountId: string | null
  toAccountName: string | null
  categoryId: string | null
  categoryName: string | null
  note: string | null
  recurringRuleId?: string | null
  occurrenceDate?: string | null
  createdAt: string
}

export interface TransactionList {
  items: Transaction[]
  totalExpenses: number
  totalIncome: number
}

export interface BudgetItem {
  id: string
  categoryId: string
  categoryName: string
  amount: number
  spent: number
  remaining: number
}

export interface BudgetList {
  month: string
  items: BudgetItem[]
  totalBudgeted: number
  totalSpent: number
  totalRemaining: number
}

export interface SavingsData {
  account: Account
  balance: number
  movements: Transaction[]
}

export type RecurringRuleKind = 'expense' | 'debt'

export interface RecurringRuleDayAmount {
  day: number
  grossAmount: number
  discount: number
  total: number
}

export interface RecurringRule {
  id: string
  name: string
  kind: RecurringRuleKind
  amount: number
  categoryId: string
  categoryName: string
  accountId: string | null
  accountName: string | null
  days: number[]
  weekdays: number[]
  isArchived: boolean
  dayAmounts: RecurringRuleDayAmount[]
  debtId: string | null
  debtName: string | null
}

export interface RecurringRuleDayAmountInput {
  day: number
  grossAmount: number
  discount: number
}

export interface RecurringRuleInput {
  name: string
  kind: RecurringRuleKind
  amount: number
  categoryId: string
  accountId?: string | null
  days?: number[]
  weekdays?: number[]
  dayAmounts?: RecurringRuleDayAmountInput[]
  debtId?: string | null
}

export type CalendarEventType = 'expense' | 'debt' | 'cardPayment' | 'cardCutoff'

export interface CalendarEvent {
  date: string
  type: CalendarEventType
  name: string
  amount: number | null
  detail: string
  recurringRuleId: string | null
  categoryId: string | null
  defaultAccountId: string | null
  cardAccountId: string | null
  paid: boolean
  paidTransactionId: string | null
}

export interface CalendarData {
  events: CalendarEvent[]
  fixedTotal: number
  debtTotal: number
  monthlyCommitment: number
}

export interface CategorySpending {
  categoryId: string
  categoryName: string
  amount: number
  previousAmount: number
  variation: number
}

export interface SummaryReport {
  month: string
  totalExpenses: number
  totalIncome: number
  net: number
  totalPreviousExpenses: number
  categories: CategorySpending[]
}

export interface EvolutionItem {
  month: string
  expenses: number
  income: number
  net: number
}

export interface EvolutionReport {
  items: EvolutionItem[]
}

export interface CardReportItem {
  accountId: string
  name: string
  debt: number
  creditLimit: number | null
  availableCredit: number | null
  charges: number
  payments: number
}

export interface CardsReport {
  month: string
  items: CardReportItem[]
  totalDebt: number
  totalCreditLimit: number
  totalAvailableCredit: number
  totalCharges: number
  totalPayments: number
}

export type DebtKind = 'normal' | 'card' | 'extrafinanciamiento'

export interface DebtPayment {
  id: string
  movementId: string | null
  amount: number
  date: string
  note: string | null
  interestApplied: number
  capitalApplied: number
  unapplied: number
  capitalAfter: number
  interestAfter: number
  createdAt: string
}

export interface DebtAdjustment {
  id: string
  date: string
  previousCapital: number
  previousAccruedInterest: number
  newCapital: number
  newAccruedInterest: number
  note: string | null
  createdAt: string
}

export interface Debt {
  id: string
  name: string
  kind: DebtKind
  annualRate: number | null
  balance: number
  balanceDate: string
  monthlyPayment: number
  dueDay: number
  accountId: string | null
  accountName: string | null
  isArchived: boolean
  capitalBalance: number
  accruedInterest: number
  totalBalance: number
  payments: DebtPayment[]
  adjustments: DebtAdjustment[]
}

export interface DebtAdjustmentInput {
  date?: string
  newCapital: number
  newAccruedInterest: number
  note?: string
}

export interface DebtAdjustmentResult {
  debt: Debt
  adjustment: DebtAdjustment
}

export interface DebtInput {
  name: string
  kind: DebtKind
  annualRate: number | null
  balance: number
  balanceDate: string
  monthlyPayment: number
  dueDay: number
}

export interface DebtPaymentInput {
  amount: number
  date?: string
  note?: string
}

export interface DebtPaymentResult {
  debt: Debt
  payment: DebtPayment
}

export interface DebtProjection {
  months: number
  payoffDate: string | null
  totalInterest: number
  totalPaid: number
  nonAmortizing: boolean
}

export interface DebtAnalysisItem {
  rank: number
  id: string
  name: string
  kind: DebtKind
  annualRate: number | null
  capitalBalance: number
  accruedInterest: number
  totalBalance: number
  monthlyPayment: number
  dueDay: number
  payoffMonth: number | null
  payoffDate: string | null
}

export interface DebtAnalysis {
  asOfDate: string
  extraMonthly: number
  totalBalance: number
  totalMonthlyPayment: number
  snowball: DebtAnalysisItem[]
  projection: DebtProjection
  baseline: DebtProjection
}

export interface ImportCardsResult {
  imported: number
  debts: Debt[]
}

export type SavingsGoalMovementType = 'contribution' | 'withdrawal'

export interface SavingsGoalMovement {
  id: string
  type: SavingsGoalMovementType
  amount: number
  date: string
  note: string | null
}

export interface SavingsGoal {
  id: string
  name: string
  targetAmount: number
  targetDate: string | null
  savedAmount: number
  remaining: number
  progress: number
  isArchived: boolean
  movements: SavingsGoalMovement[]
}

export interface CardCap {
  cardId: string
  name: string
  accumulated: number
  limit: number
  remaining: number
  topped: boolean
}

export interface CardPurchase {
  id: string
  cardId: string
  cardName: string
  category: string
  amount: number
  returnRate: number
  savings: number
  capAmount: number
  countsTowardCap: boolean
  date: string
  note: string | null
  createdAt: string
}

export interface PurchaseList {
  month: string
  purchases: CardPurchase[]
  caps: CardCap[]
}

export interface RegisterPurchaseInput {
  cardId: string
  category: string
  amount: number
  returnRate: number
  savings: number
  countsTowardCap: boolean
  date: string
  note?: string | null
}

export interface PushConfig {
  enabled: boolean
  publicKey: string | null
  hour: number
}

export interface PushSubscriptionPayload {
  endpoint: string
  keys: {
    p256dh: string
    auth: string
  }
}

export interface PushTestResult {
  sent: number
  expired: number
  failed: number
}

export interface SavingsGoalInput {
  name: string
  targetAmount: number
  targetDate?: string | null
}

export interface AdjustmentResult {
  movement: Transaction
  account: Account
}

async function request<T>(path: string, options: RequestInit = {}): Promise<T> {
  const headers = new Headers(options.headers)
  if (options.body !== undefined && !headers.has('Content-Type')) {
    headers.set('Content-Type', 'application/json')
  }

  let response: Response
  try {
    response = await fetch(path, { credentials: 'same-origin', ...options, headers })
  } catch {
    throw new ApiError('No se pudo conectar con el servidor.', 'NETWORK_ERROR', 0)
  }

  if (response.status === 204) {
    return undefined as T
  }

  const text = await response.text()
  let payload: unknown = null
  if (text) {
    try {
      payload = JSON.parse(text)
    } catch {
      payload = null
    }
  }

  if (!response.ok) {
    const body = payload as { code?: string; message?: string } | null
    if (response.status === 401 && !path.startsWith('/api/auth')) {
      window.dispatchEvent(new Event('cf:unauthorized'))
    }
    throw new ApiError(
      body?.message ?? 'Ocurrió un error inesperado.',
      body?.code ?? 'ERROR',
      response.status,
    )
  }

  return payload as T
}

function jsonBody(value: unknown): string {
  return JSON.stringify(value)
}

export const api = {
  login: (email: string, password: string) =>
    request<{ email: string }>('/api/auth/login', {
      method: 'POST',
      body: jsonBody({ email, password }),
    }),
  logout: () => request<void>('/api/auth/logout', { method: 'POST' }),
  me: () => request<{ email: string }>('/api/auth/me'),

  getAccounts: (includeArchived = false) =>
    request<Account[]>(`/api/accounts${includeArchived ? '?includeArchived=true' : ''}`),
  createAccount: (input: {
    name: string
    type: Exclude<AccountType, 'savings'>
    initialAmount?: number
    creditLimit?: number | null
    cutoffDay?: number | null
    dueDay?: number | null
  }) => request<Account>('/api/accounts', { method: 'POST', body: jsonBody(input) }),
  updateAccount: (
    id: string,
    input: { name: string; creditLimit?: number | null; cutoffDay?: number | null; dueDay?: number | null },
  ) => request<Account>(`/api/accounts/${id}`, { method: 'PUT', body: jsonBody(input) }),
  archiveAccount: (id: string) => request<Account>(`/api/accounts/${id}/archive`, { method: 'POST' }),
  restoreAccount: (id: string) => request<Account>(`/api/accounts/${id}/restore`, { method: 'POST' }),
  adjustAccount: (id: string, input: { actualBalance: number; date?: string; note?: string }) =>
    request<AdjustmentResult>(`/api/accounts/${id}/adjust`, { method: 'POST', body: jsonBody(input) }),

  getCategories: (includeArchived = false) =>
    request<Category[]>(`/api/categories${includeArchived ? '?includeArchived=true' : ''}`),
  createCategory: (input: { name: string; kind: CategoryKind }) =>
    request<Category>('/api/categories', { method: 'POST', body: jsonBody(input) }),
  updateCategory: (id: string, input: { name: string }) =>
    request<Category>(`/api/categories/${id}`, { method: 'PUT', body: jsonBody(input) }),
  archiveCategory: (id: string) => request<Category>(`/api/categories/${id}/archive`, { method: 'POST' }),
  restoreCategory: (id: string) => request<Category>(`/api/categories/${id}/restore`, { method: 'POST' }),

  getTransactions: (filters: {
    from?: string
    to?: string
    accountId?: string
    categoryId?: string
    type?: string
  } = {}) => {
    const params = new URLSearchParams()
    Object.entries(filters).forEach(([key, value]) => {
      if (value) params.set(key, value)
    })
    const query = params.toString()
    return request<TransactionList>(`/api/transactions${query ? `?${query}` : ''}`)
  },
  createTransaction: (input: {
    type: TransactionType
    amount: number
    date: string
    fromAccountId?: string | null
    toAccountId?: string | null
    categoryId?: string | null
    note?: string | null
  }) => request<Transaction>('/api/transactions', { method: 'POST', body: jsonBody(input) }),
  updateTransaction: (
    id: string,
    input: {
      type: TransactionType
      amount: number
      date: string
      fromAccountId?: string | null
      toAccountId?: string | null
      categoryId?: string | null
      note?: string | null
    },
  ) => request<Transaction>(`/api/transactions/${id}`, { method: 'PUT', body: jsonBody(input) }),
  deleteTransaction: (id: string) => request<void>(`/api/transactions/${id}`, { method: 'DELETE' }),

  getBudgets: (month: string) => request<BudgetList>(`/api/budgets?month=${encodeURIComponent(month)}`),
  saveBudget: (input: { month: string; categoryId: string; amount: number }) =>
    request<BudgetItem>('/api/budgets', { method: 'PUT', body: jsonBody(input) }),
  deleteBudget: (id: string) => request<void>(`/api/budgets/${id}`, { method: 'DELETE' }),
  copyPreviousBudgets: (month: string) =>
    request<{ copied: number }>('/api/budgets/copy-previous', {
      method: 'POST',
      body: jsonBody({ month }),
    }),

  getSavings: () => request<SavingsData>('/api/savings'),
  addSavingsEntry: (input: { amount: number; date: string; note?: string; goalId?: string }) =>
    request<Transaction>('/api/savings/entries', { method: 'POST', body: jsonBody(input) }),
  withdrawSavings: (input: { amount: number; date: string; note?: string; goalId?: string }) =>
    request<Transaction>('/api/savings/withdrawals', { method: 'POST', body: jsonBody(input) }),

  getRecurringRules: (includeArchived = false) =>
    request<RecurringRule[]>(`/api/recurring-rules${includeArchived ? '?includeArchived=true' : ''}`),
  createRecurringRule: (input: RecurringRuleInput) =>
    request<RecurringRule>('/api/recurring-rules', { method: 'POST', body: jsonBody(input) }),
  updateRecurringRule: (id: string, input: RecurringRuleInput) =>
    request<RecurringRule>(`/api/recurring-rules/${id}`, { method: 'PUT', body: jsonBody(input) }),
  archiveRecurringRule: (id: string) =>
    request<RecurringRule>(`/api/recurring-rules/${id}/archive`, { method: 'POST' }),
  restoreRecurringRule: (id: string) =>
    request<RecurringRule>(`/api/recurring-rules/${id}/restore`, { method: 'POST' }),
  getCalendar: (from: string, to: string) =>
    request<CalendarData>(`/api/calendar?from=${encodeURIComponent(from)}&to=${encodeURIComponent(to)}`),
  payCalendarOccurrence: (input: {
    recurringRuleId: string
    occurrenceDate: string
    amount: number
    fromAccountId?: string
    note?: string
    goalId?: string
  }) => request<Transaction>('/api/calendar/pay', { method: 'POST', body: jsonBody(input) }),

  getReportSummary: (month: string) =>
    request<SummaryReport>(`/api/reports/summary?month=${encodeURIComponent(month)}`),
  getReportEvolution: (to: string, months = 12) =>
    request<EvolutionReport>(
      `/api/reports/evolution?to=${encodeURIComponent(to)}&months=${encodeURIComponent(String(months))}`,
    ),
  getReportCards: (month: string) =>
    request<CardsReport>(`/api/reports/cards?month=${encodeURIComponent(month)}`),

  getDebts: (includeArchived = false) =>
    request<Debt[]>(`/api/debts${includeArchived ? '?includeArchived=true' : ''}`),
  getDebtAnalysis: (extraMonthly = 0) =>
    request<DebtAnalysis>(`/api/debts/analysis?extraMonthly=${encodeURIComponent(String(extraMonthly))}`),
  createDebt: (input: DebtInput) =>
    request<Debt>('/api/debts', { method: 'POST', body: jsonBody(input) }),
  updateDebt: (id: string, input: DebtInput) =>
    request<Debt>(`/api/debts/${id}`, { method: 'PUT', body: jsonBody(input) }),
  archiveDebt: (id: string) =>
    request<Debt>(`/api/debts/${id}/archive`, { method: 'POST' }),
  restoreDebt: (id: string) =>
    request<Debt>(`/api/debts/${id}/restore`, { method: 'POST' }),
  importCardsToDebts: () =>
    request<ImportCardsResult>('/api/debts/import-cards', { method: 'POST' }),
  addDebtPayment: (debtId: string, input: DebtPaymentInput) =>
    request<DebtPaymentResult>(`/api/debts/${debtId}/payments`, { method: 'POST', body: jsonBody(input) }),
  updateDebtPayment: (debtId: string, paymentId: string, input: DebtPaymentInput) =>
    request<DebtPaymentResult>(`/api/debts/${debtId}/payments/${paymentId}`, {
      method: 'PUT',
      body: jsonBody(input),
    }),
  deleteDebtPayment: (debtId: string, paymentId: string) =>
    request<Debt>(`/api/debts/${debtId}/payments/${paymentId}`, { method: 'DELETE' }),
  addDebtAdjustment: (debtId: string, input: DebtAdjustmentInput) =>
    request<DebtAdjustmentResult>(`/api/debts/${debtId}/adjustments`, {
      method: 'POST',
      body: jsonBody(input),
    }),
  deleteDebtAdjustment: (debtId: string, adjustmentId: string) =>
    request<Debt>(`/api/debts/${debtId}/adjustments/${adjustmentId}`, { method: 'DELETE' }),

  getSavingsGoals: (includeArchived = false) =>
    request<SavingsGoal[]>(`/api/savings-goals${includeArchived ? '?includeArchived=true' : ''}`),
  createSavingsGoal: (input: SavingsGoalInput) =>
    request<SavingsGoal>('/api/savings-goals', { method: 'POST', body: jsonBody(input) }),
  updateSavingsGoal: (id: string, input: SavingsGoalInput) =>
    request<SavingsGoal>(`/api/savings-goals/${id}`, { method: 'PUT', body: jsonBody(input) }),
  archiveSavingsGoal: (id: string) =>
    request<SavingsGoal>(`/api/savings-goals/${id}/archive`, { method: 'POST' }),
  restoreSavingsGoal: (id: string) =>
    request<SavingsGoal>(`/api/savings-goals/${id}/restore`, { method: 'POST' }),
  contributeToGoal: (id: string, input: { amount: number; date?: string; note?: string }) =>
    request<SavingsGoal>(`/api/savings-goals/${id}/contributions`, { method: 'POST', body: jsonBody(input) }),
  withdrawFromGoal: (id: string, input: { amount: number; date?: string; note?: string }) =>
    request<SavingsGoal>(`/api/savings-goals/${id}/withdrawals`, { method: 'POST', body: jsonBody(input) }),

  getPurchases: (month: string) =>
    request<PurchaseList>(`/api/purchases?month=${encodeURIComponent(month)}`),
  registerPurchase: (input: RegisterPurchaseInput) =>
    request<CardPurchase>('/api/purchases', { method: 'POST', body: jsonBody(input) }),
  deletePurchase: (id: string) => request<void>(`/api/purchases/${id}`, { method: 'DELETE' }),
  resetPurchasesMonth: (month: string) =>
    request<{ deleted: number }>('/api/purchases/reset', {
      method: 'POST',
      body: jsonBody({ month }),
    }),

  getPushConfig: () => request<PushConfig>('/api/notifications/config'),
  subscribePush: (input: PushSubscriptionPayload) =>
    request<void>('/api/notifications/subscriptions', { method: 'POST', body: jsonBody(input) }),
  unsubscribePush: (endpoint: string) =>
    request<void>('/api/notifications/unsubscribe', {
      method: 'POST',
      body: jsonBody({ endpoint }),
    }),
  sendTestPush: () => request<PushTestResult>('/api/notifications/test', { method: 'POST' }),
}

export function errorMessage(error: unknown): string {
  if (error instanceof ApiError) return error.message
  if (error instanceof Error) return error.message
  return 'Ocurrió un error inesperado.'
}
