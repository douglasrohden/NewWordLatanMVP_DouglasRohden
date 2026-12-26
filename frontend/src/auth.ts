import { createContext, useContext } from 'react'
import type { Me } from './types.ts'

export type Auth = { me: Me; logout: () => void }

export const AuthContext = createContext<Auth | null>(null)

// Who is logged in. Only works inside the app shell, where there is always a user.
export function useAuth() {
  const auth = useContext(AuthContext)
  if (!auth) throw new Error('useAuth must be used inside AuthContext')
  return auth
}
