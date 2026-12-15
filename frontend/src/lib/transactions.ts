import type { Account, AccountType, Transaction, TransactionType } from '../api/client'

export const TRANSACTION_TYPE_LABELS: Record<TransactionType, string> = {
  expense: 'Gasto',
  income: 'Ingreso',
  transfer: 'Transferencia',
  adjustment: 'Ajuste',
  savings: 'Ahorro',
}

export const ACCOUNT_TYPE_LABELS: Record<AccountType, string> = {
  cash: 'Efectivo',
  bank: 'Banco',
  card: 'Tarjeta',
  savings: 'Ahorro',
}

export function accountOptionLabel(account: Account): string {
  return `${account.name} · ${ACCOUNT_TYPE_LABELS[account.type]}`
}

/** Signed amount for display, or null for transfers (neutral: money just moves). */
export function transactionSignedAmount(transaction: Transaction): number | null {
  if (transaction.type === 'expense') return -transaction.amount
  if (transaction.type === 'income') return transaction.amount
  if (transaction.type === 'adjustment' || transaction.type === 'savings') {
    return transaction.toAccountId ? transaction.amount : -transaction.amount
  }
  return null
}

export function transactionTitle(transaction: Transaction): string {
  if (transaction.type === 'expense') return transaction.categoryName ?? 'Gasto'
  if (transaction.type === 'income') return transaction.categoryName ?? 'Ingreso'
  if (transaction.type === 'transfer') {
    return `${transaction.fromAccountName ?? '?'} → ${transaction.toAccountName ?? '?'}`
  }
  if (transaction.type === 'savings') {
    return transaction.toAccountId ? 'Aporte a la meta' : 'Retiro de la meta'
  }
  return `Ajuste · ${transaction.toAccountName ?? transaction.fromAccountName ?? 'Cuenta'}`
}

export function transactionSubtitle(transaction: Transaction): string {
  if (transaction.type === 'expense') return transaction.fromAccountName ?? ''
  if (transaction.type === 'income') return transaction.toAccountName ?? ''
  if (transaction.type === 'transfer') return transaction.note ?? 'Transferencia'
  if (transaction.type === 'savings') {
    const account = transaction.toAccountName ?? transaction.fromAccountName ?? 'Ahorro'
    return transaction.note ? `${account} · ${transaction.note}` : account
  }
  return transaction.note ?? 'Ajuste manual'
}

export function transactionAccountId(transaction: Transaction): string | null {
  return transaction.fromAccountId ?? transaction.toAccountId ?? null
}
