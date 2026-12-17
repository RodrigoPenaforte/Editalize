import { defineStore } from 'pinia'
import { fetchContests, type ContestSummary } from './api'

export const useContestStore = defineStore('contests', {
  state: () => ({
    ownerId: null as string | null,
    items: [] as ContestSummary[],
    total: 0,
    page: 1,
    scope: 'active',
    search: '',
    limitConfigured: false,
    contestLimit: null as number | null,
    contestsUsed: 0,
    loading: false,
    error: '',
  }),
  actions: {
    reset() {
      this.items = []
      this.total = 0
      this.page = 1
      this.scope = 'active'
      this.search = ''
      this.limitConfigured = false
      this.contestLimit = null
      this.contestsUsed = 0
      this.error = ''
    },
    async load(ownerId: string | null) {
      if (this.ownerId !== ownerId) {
        this.reset()
        this.ownerId = ownerId
      }

      this.loading = true
      this.error = ''
      try {
        const result = await fetchContests(this.search, this.scope, this.page)
        this.items = result.items
        this.total = result.total
        this.limitConfigured = result.limitConfigured
        this.contestLimit = result.contestLimit
        this.contestsUsed = result.contestsUsed
      } catch {
        this.error = 'Não foi possível carregar os concursos.'
      } finally {
        this.loading = false
      }
    },
  },
})
