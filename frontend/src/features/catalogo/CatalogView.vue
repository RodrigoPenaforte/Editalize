<script setup lang="ts">
import { computed, onMounted, ref, watch } from 'vue'
import { RouterLink } from 'vue-router'
import { addCatalogContest, loadFilters, searchCatalog, type CatalogFilters, type CatalogItem, type CatalogPage } from './api'

const text = ref('')
const region = ref<string | null>(null)
const state = ref<string | null>(null)
const board = ref<string | null>(null)
const year = ref<number | null>(null)
const situation = ref<string | null>(null)
const page = ref(1)
const loading = ref(false)
const error = ref('')
const notice = ref('')
const filters = ref<CatalogFilters>({ regions: [], states: [], boards: [], years: [] })
const result = ref<CatalogPage>({ items: [], page: 1, pageSize: 12, total: 0, updatedAt: null })
const adding = ref<string | null>(null)
let timer = 0

const pages = computed(() => Math.max(1, Math.ceil(result.value.total / 12)))
const situations = [
  { title: 'Todas as situações', value: null },
  { title: 'Inscrições abertas', value: 'Open' },
  { title: 'Inscrições encerradas', value: 'Closed' },
  { title: 'Previstos', value: 'Expected' },
]

function shown(value: string | number | null | undefined) {
  return value === null || value === undefined || value === '' ? 'Não informado' : String(value)
}

function money(value: number | null) {
  return value === null ? null : value.toLocaleString('pt-BR', { style: 'currency', currency: 'BRL' })
}

function pay(item: CatalogItem) {
  const minimum = money(item.salaryMin)
  const maximum = money(item.salaryMax)
  if (!minimum && !maximum) return 'Não informado'
  if (minimum && maximum && minimum !== maximum) return `${minimum} a ${maximum}`
  return minimum ?? maximum ?? 'Não informado'
}

function period(item: CatalogItem) {
  if (!item.registrationStart && !item.registrationEnd) return 'Não informado'
  return `${item.registrationStart ?? 'Não informado'} a ${item.registrationEnd ?? 'Não informado'}`
}

function place(item: CatalogItem) {
  const parts = [item.city, item.state, item.region].filter((part) => part)
  return parts.length ? parts.join(' · ') : 'Não informado'
}

async function reload() {
  loading.value = true
  error.value = ''
  try {
    result.value = await searchCatalog({
      q: text.value,
      region: region.value ?? '',
      uf: state.value ?? '',
      board: board.value ?? '',
      year: year.value ? String(year.value) : '',
      situation: situation.value ?? '',
      page: page.value,
    })
  } catch {
    error.value = 'Não foi possível pesquisar o catálogo.'
  } finally {
    loading.value = false
  }
}

function schedule() {
  window.clearTimeout(timer)
  timer = window.setTimeout(() => {
    if (page.value === 1) {
      void reload()
      return
    }

    page.value = 1
  }, 350)
}

async function add(item: CatalogItem) {
  adding.value = item.id
  notice.value = ''
  error.value = ''
  try {
    const outcome = await addCatalogContest(item.id)
    item.added = true
    notice.value = outcome.alreadyAdded ? outcome.message : 'Concurso adicionado a Meus Concursos.'
  } catch (caught) {
    error.value = caught instanceof Error ? caught.message : 'Não foi possível adicionar o concurso.'
  } finally {
    adding.value = null
  }
}

onMounted(async () => {
  try {
    filters.value = await loadFilters()
  } catch {
    error.value = 'Não foi possível carregar os filtros.'
  }
  await reload()
})

watch([region, state, board, year, situation], () => {
  if (page.value === 1) {
    void reload()
    return
  }

  page.value = 1
})

watch(page, () => {
  void reload()
})
</script>

<template>
  <div>
    <p class="kicker">Catálogo público</p>
    <h1 class="text-h3 mb-2">Encontre seu Concurso</h1>
    <p class="lede">Encontre oportunidades e organize sua preparação em um só lugar.</p>
    <p class="text-body-2 mb-6">
      Esta lista reúne os registros disponíveis nas fontes consultadas. Ela não representa todos os concursos do Brasil.
    </p>

    <v-text-field
      v-model="text"
      label="Pesquisa"
      placeholder="Pesquise por concurso, órgão, banca ou palavra-chave..."
      hide-details
      class="mb-4"
      @update:model-value="schedule"
    />

    <div class="d-flex flex-wrap ga-4 mb-6">
      <v-select v-model="region" :items="filters.regions" label="Região" clearable hide-details style="min-width: 11rem; flex: 1" />
      <v-select v-model="state" :items="filters.states" label="Estado" clearable hide-details style="min-width: 8rem; flex: 1" />
      <v-select v-model="board" :items="filters.boards" label="Banca organizadora" clearable hide-details style="min-width: 14rem; flex: 2" />
      <v-select v-model="year" :items="filters.years" label="Ano" clearable hide-details style="min-width: 8rem; flex: 1" />
      <v-select v-model="situation" :items="situations" item-title="title" item-value="value" label="Situação" clearable hide-details style="min-width: 14rem; flex: 1" />
    </div>

    <v-alert v-if="error" type="error" class="mb-4">{{ error }}</v-alert>
    <v-alert v-if="notice" type="success" class="mb-4">{{ notice }}</v-alert>
    <v-progress-linear v-if="loading" indeterminate color="primary" class="mb-4" />

    <p v-if="!loading && result.total === 0" class="note">Nenhuma oportunidade foi localizada nas fontes consultadas.</p>

    <article v-for="item in result.items" :key="item.id" class="entry">
      <div>
        <h2>{{ item.institution }}</h2>
        <p>{{ item.acronym || 'Sigla não informada' }} · {{ item.board || 'Banca não informada' }}</p>
        <p>{{ place(item) }} · {{ item.sphere || 'Esfera não informada' }} · {{ shown(item.year) }}</p>
        <p>Edital {{ shown(item.noticeNumber) }} · {{ item.situationLabel }}</p>
        <p>Vagas: {{ shown(item.vacancies) }}<span v-if="item.reserveList"> · Cadastro de reserva</span></p>
        <p>Remuneração: {{ pay(item) }}</p>
        <p>Escolaridade: {{ shown(item.education) }}</p>
        <p>Inscrições: {{ period(item) }}</p>
        <p>Prova: {{ shown(item.examDate) }}</p>
        <p v-for="source in item.sources" :key="source.code">
          {{ source.code }} · {{ source.license }} · coleta {{ source.collectedAt.slice(0, 10) }}
          <span v-if="source.checkedOn"> · conferido {{ source.checkedOn }}</span>
          <a v-if="source.recordUrl" :href="source.recordUrl" target="_blank" rel="noopener noreferrer"> · registro original</a>
        </p>
      </div>
      <div class="d-flex flex-column align-start ga-2">
        <a v-if="item.noticeUrl" :href="item.noticeUrl" target="_blank" rel="noopener noreferrer">Edital oficial</a>
        <span v-else>Edital não informado</span>
        <v-btn v-if="!item.added" color="primary" :loading="adding === item.id" @click="add(item)">Adicionar aos meus concursos</v-btn>
        <RouterLink v-else to="/app/concursos">Já está em Meus Concursos</RouterLink>
      </div>
    </article>

    <div v-if="pages > 1" class="d-flex align-center justify-space-between mt-6">
      <v-btn variant="text" :disabled="page <= 1" @click="page -= 1">Anterior</v-btn>
      <span>{{ page }} de {{ pages }}</span>
      <v-btn variant="text" :disabled="page >= pages" @click="page += 1">Próxima</v-btn>
    </div>

    <p class="text-body-2 mt-8">
      Fontes de dados: <a href="https://radardeconcurso.com.br/dados" target="_blank" rel="noopener noreferrer">Radar Concursos</a>
      e <a href="https://www.vagalix.com.br/dados/" target="_blank" rel="noopener noreferrer">Vagalix</a>.
      Licença Creative Commons Atribuição 4.0 Internacional (CC BY 4.0).
      <span v-if="result.updatedAt"> Última importação: {{ result.updatedAt.slice(0, 16).replace('T', ' ') }}.</span>
    </p>
  </div>
</template>
