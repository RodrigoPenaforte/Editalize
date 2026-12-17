import { defineStore } from 'pinia'
import { fetchCurrentUser, logoutAccount } from '../features/auth/api'

export interface CurrentUser {
  id: string
  name: string
  email: string
  emailConfirmed: boolean
  roles: string[]
  mfaEnabled: boolean
  mfaSatisfied: boolean
  accountStatus: string
  planCode: string | null
}

export const useSessionStore = defineStore('session', {
  state: () => ({
    user: null as CurrentUser | null,
    loaded: false,
  }),
  getters: {
    isAuthenticated: (state) => state.user !== null,
    isOwner: (state) => state.user?.roles.includes('Owner') ?? false,
    mfaReady: (state) => state.user?.mfaSatisfied === true,
    role: (state) => state.user?.roles[0] ?? null,
  },
  actions: {
    async load(force = false) {
      if (this.loaded && !force) {
        return
      }

      try {
        this.user = await fetchCurrentUser()
      } catch {
        this.user = null
      } finally {
        this.loaded = true
      }
    },
    setUser(user: CurrentUser | null) {
      this.user = user
      this.loaded = true
    },
    async logout() {
      await logoutAccount()
      this.user = null
      this.loaded = true
    },
  },
})
