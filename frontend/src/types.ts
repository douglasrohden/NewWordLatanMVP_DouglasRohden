// Shapes of the JSON that the API sends and receives.

export type Role = 'Admin' | 'Usuario'
export type CategoryType = 'Ingreso' | 'Pago'
export type Recurrence = 'Unica' | 'Semanal' | 'Quincenal' | 'Mensual'
export type Priority = 'Esencial' | 'NoEsencial'
export type InstallmentStatus = 'Pendiente' | 'Pagada'

export type Me = { email: string; role: Role; currentBalance: number }

export type User = { id: number; email: string; role: Role; isActive: boolean }

export type Category = { id: number; name: string; type: CategoryType }

export type Income = {
  id: number
  description: string
  categoryId: number | null
  categoryName: string | null
  amount: number
  date: string
  recurrence: Recurrence
}

export type Installment = { number: number; amount: number; dueDate: string; status: InstallmentStatus }

export type PaymentListItem = {
  id: number
  description: string
  categoryId: number
  categoryName: string
  totalAmount: number
  firstDueDate: string
  installmentCount: number
  paidInstallments: number
  priority: Priority
  version: number
}

export type Payment = Omit<PaymentListItem, 'paidInstallments'> & { installments: Installment[] }

export type Page<T> = { items: T[]; total: number; page: number; pageSize: number }

export type ForecastDay = { date: string; income: number; payments: number; balance: number }

export type RiskWeek = { from: string; to: string; firstNegativeDay: string; lowestBalance: number }

export type UpcomingPayment = {
  commitmentId: number | null
  description: string
  number: number
  installmentCount: number
  amount: number
  dueDate: string
}

export type Forecast = {
  today: string
  currentBalance: number
  safeToSpendToday: number
  balanceIn30Days: number
  balanceIn60Days: number
  balanceIn90Days: number
  days: ForecastDay[]
  riskWeeks: RiskWeek[]
  upcomingPayments: UpcomingPayment[]
}

export type Simulation = { current: Forecast; simulated: Forecast }

// How each option is shown to the user.
export const recurrenceLabels: Record<Recurrence, string> = {
  Unica: 'Una sola vez',
  Semanal: 'Cada semana',
  Quincenal: 'Cada 15 días',
  Mensual: 'Cada mes',
}

export const priorityLabels: Record<Priority, string> = {
  Esencial: 'Esencial',
  NoEsencial: 'No esencial',
}
