import { apiFetch, readApiError } from '../../shared/api/client'

export interface AdminUser {
  id: string
  name: string
  email: string
  emailConfirmed: boolean
  createdAt: string
  accountStatus: string
  roles: string[]
  planCode: string | null
}

export interface AdminUserDetail extends AdminUser {
  usageRecorded: boolean
}

export interface UserPage {
  items: AdminUser[]
  total: number
  page: number
  pageSize: number
}

export interface AdminSummary {
  users: number
  suspended: number
  usageRecorded: boolean
}

export async function fetchSummary(): Promise<AdminSummary> {
  const response = await apiFetch('/api/admin/summary')
  if (!response.ok) {
    throw await readApiError(response)
  }

  return response.json() as Promise<AdminSummary>
}

export async function fetchUsers(search: string, page: number): Promise<UserPage> {
  const params = new URLSearchParams({
    page: String(page),
    pageSize: '20',
    sort: 'name',
    direction: 'asc',
  })
  if (search.trim()) {
    params.set('search', search.trim())
  }

  const response = await apiFetch(`/api/admin/users?${params.toString()}`)
  if (!response.ok) {
    throw await readApiError(response)
  }

  return response.json() as Promise<UserPage>
}

export async function fetchUser(id: string): Promise<AdminUserDetail> {
  const response = await apiFetch(`/api/admin/users/${id}`)
  if (!response.ok) {
    throw await readApiError(response)
  }

  return response.json() as Promise<AdminUserDetail>
}

export async function changeAccount(id: string, suspend: boolean): Promise<void> {
  const response = await apiFetch(`/api/admin/users/${id}/${suspend ? 'suspend' : 'reactivate'}`, { method: 'POST' })
  if (!response.ok) {
    throw await readApiError(response)
  }
}
