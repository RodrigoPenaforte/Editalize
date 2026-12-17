import { apiFetch, readApiError } from '../../shared/api/client'

export interface ContestSummary {
  id: string
  name: string
  institution: string | null
  board: string | null
  role: string | null
  region: string | null
  year: number | null
  examDate: string | null
  situation: string
  archived: boolean
  updatedAt: string
}

export interface ContestDetails extends ContestSummary {
  notes: string | null
  createdAt: string
}

export interface ContestList {
  items: ContestSummary[]
  page: number
  pageSize: number
  total: number
  limitConfigured: boolean
  contestLimit: number | null
  contestsUsed: number
}

export interface ContestInput {
  name: string
  institution: string | null
  board: string | null
  role: string | null
  region: string | null
  year: number | null
  examDate: string | null
  notes: string | null
  situation: string
}

export interface ContestCreated {
  contest: ContestDetails
  limitConfigured: boolean
  contestLimit: number | null
  contestsUsed: number
}

export async function fetchContests(search: string, scope: string, page: number): Promise<ContestList> {
  const params = new URLSearchParams({ scope, page: String(page), pageSize: '12' })
  if (search.trim()) {
    params.set('search', search.trim())
  }

  const response = await apiFetch(`/api/concursos?${params}`)
  if (!response.ok) {
    throw await readApiError(response)
  }

  return response.json() as Promise<ContestList>
}

export async function fetchContest(id: string): Promise<ContestDetails> {
  const response = await apiFetch(`/api/concursos/${id}`)
  if (!response.ok) {
    throw await readApiError(response)
  }

  return response.json() as Promise<ContestDetails>
}

export async function createContest(input: ContestInput): Promise<ContestCreated> {
  const response = await apiFetch('/api/concursos', { method: 'POST', body: JSON.stringify(input) })
  if (!response.ok) {
    throw await readApiError(response)
  }

  return response.json() as Promise<ContestCreated>
}

export async function updateContest(id: string, input: ContestInput): Promise<ContestDetails> {
  const response = await apiFetch(`/api/concursos/${id}`, { method: 'PUT', body: JSON.stringify(input) })
  if (!response.ok) {
    throw await readApiError(response)
  }

  return response.json() as Promise<ContestDetails>
}

export async function archiveContest(id: string): Promise<void> {
  const response = await apiFetch(`/api/concursos/${id}/arquivar`, { method: 'POST' })
  if (!response.ok) {
    throw await readApiError(response)
  }
}

export async function reactivateContest(id: string): Promise<void> {
  const response = await apiFetch(`/api/concursos/${id}/reativar`, { method: 'POST' })
  if (!response.ok) {
    throw await readApiError(response)
  }
}

export async function deleteContest(id: string): Promise<void> {
  const response = await apiFetch(`/api/concursos/${id}`, { method: 'DELETE' })
  if (!response.ok) {
    throw await readApiError(response)
  }
}
