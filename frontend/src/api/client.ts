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
export type TransactionType = 'expense' | 'income' | 'transfer' | 'adjustment'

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
  addSavingsEntry: (input: { amount: number; date: string; fromAccountId: string; note?: string }) =>
    request<Transaction>('/api/savings/entries', { method: 'POST', body: jsonBody(input) }),
  withdrawSavings: (input: { amount: number; date: string; toAccountId: string; note?: string }) =>
    request<Transaction>('/api/savings/withdrawals', { method: 'POST', body: jsonBody(input) }),
}

export function errorMessage(error: unknown): string {
  if (error instanceof ApiError) return error.message
  if (error instanceof Error) return error.message
  return 'Ocurrió un error inesperado.'
}
