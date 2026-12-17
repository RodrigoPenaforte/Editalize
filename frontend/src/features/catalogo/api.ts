import { apiFetch, readApiError } from '../../shared/api/client'

export type CatalogSource = {
  code: string
  homeUrl: string
  recordUrl: string | null
  license: string
  collectedAt: string
  checkedOn: string | null
}

export type CatalogItem = {
  id: string
  institution: string
  acronym: string | null
  board: string | null
  state: string | null
  city: string | null
  region: string | null
  sphere: string | null
  year: number | null
  noticeNumber: string | null
  vacancies: number | null
  reserveList: boolean | null
  salaryMin: number | null
  salaryMax: number | null
  education: string | null
  registrationStart: string | null
  registrationEnd: string | null
  examDate: string | null
  situationLabel: string
  noticeUrl: string | null
  added: boolean
  sources: CatalogSource[]
}

export type CatalogPage = {
  items: CatalogItem[]
  page: number
  pageSize: number
  total: number
  updatedAt: string | null
}

export type CatalogFilters = {
  regions: string[]
  states: string[]
  boards: string[]
  years: number[]
}

export type CatalogSearch = {
  q: string
  region: string
  uf: string
  board: string
  year: string
  situation: string
  page: number
}

export async function loadFilters(): Promise<CatalogFilters> {
  const response = await apiFetch('/api/catalogo/filtros')
  if (!response.ok) {
    throw await readApiError(response)
  }

  return response.json() as Promise<CatalogFilters>
}

export async function searchCatalog(query: CatalogSearch): Promise<CatalogPage> {
  const params = new URLSearchParams()
  if (query.q.trim()) params.set('q', query.q.trim())
  if (query.region) params.set('region', query.region)
  if (query.uf) params.set('uf', query.uf)
  if (query.board) params.set('board', query.board)
  if (query.year) params.set('year', query.year)
  if (query.situation) params.set('situation', query.situation)
  params.set('page', String(query.page))
  params.set('pageSize', '12')
  const response = await apiFetch(`/api/catalogo/oportunidades?${params.toString()}`)
  if (!response.ok) {
    throw await readApiError(response)
  }

  return response.json() as Promise<CatalogPage>
}

export async function addCatalogContest(id: string): Promise<{ contestId: string; alreadyAdded: boolean; message: string }> {
  const response = await apiFetch(`/api/catalogo/oportunidades/${id}/adicionar`, { method: 'POST' })
  const body = await response.json().catch(() => ({}))
  if (response.status === 409) {
    throw new Error(typeof body.title === 'string' ? body.title : 'O plano atual não permite cadastrar outro concurso.')
  }

  if (!response.ok) {
    throw new Error(typeof body.title === 'string' ? body.title : 'Não foi possível adicionar o concurso.')
  }

  return {
    contestId: body.contest?.id ?? '',
    alreadyAdded: Boolean(body.alreadyAdded),
    message: typeof body.message === 'string' ? body.message : 'Concurso adicionado.',
  }
}
