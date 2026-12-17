<script setup lang="ts">
import { computed, onMounted, watch } from 'vue'
import { RouterLink, useRouter } from 'vue-router'
import { useSessionStore } from '../../app/session'
import { archiveContest, reactivateContest } from './api'
import { formatDate, situationLabel } from './labels'
import { useContestStore } from './store'

const session = useSessionStore()
const store = useContestStore()
const router = useRouter()
const pageSize = 12
const pages = computed(() => Math.max(1, Math.ceil(store.total / pageSize)))

async function reload() {
  await store.load(session.user?.id ?? null)
}

async function changeScope(scope: string) {
  store.scope = scope
  store.page = 1
  await reload()
}

async function search() {
  store.page = 1
  await reload()
}

async function toggleArchive(id: string, archived: boolean) {
  store.error = ''
  try {
    if (archived) {
      await reactivateContest(id)
    } else {
      await archiveContest(id)
    }
    await reload()
  } catch {
    store.error = 'Não foi possível atualizar a situação do concurso.'
  }
}

onMounted(reload)
watch(() => session.user?.id, reload)
</script>

<template>
  <div>
    <div class="d-flex flex-wrap align-end justify-space-between ga-4 mb-6">
      <div>
        <p class="kicker">Conta</p>
        <h1 class="text-h3 mb-1">Concursos</h1>
        <p class="mb-0">{{ store.limitConfigured ? `${store.contestsUsed} de ${store.contestLimit}` : 'Limite do plano ainda sem número' }}</p>
      </div>
      <v-btn color="primary" to="/app/concursos/novo">Novo concurso</v-btn>
    </div>

    <v-alert v-if="store.error" type="error" class="mb-4">{{ store.error }}</v-alert>

    <div class="d-flex flex-wrap align-end ga-4 mb-2">
      <v-text-field
        v-model="store.search"
        label="Nome, órgão ou cargo"
        hide-details
        style="max-width: 22rem"
        @keyup.enter="search"
      />
      <v-select
        :model-value="store.scope"
        :items="[
          { title: 'Em andamento', value: 'active' },
          { title: 'Arquivados', value: 'archived' },
          { title: 'Todos', value: 'all' },
        ]"
        label="Lista"
        hide-details
        style="max-width: 14rem"
        @update:model-value="changeScope"
      />
      <v-btn variant="text" :loading="store.loading" @click="search">Pesquisar</v-btn>
    </div>

    <div v-if="store.items.length > 0">
      <article v-for="contest in store.items" :key="contest.id" class="entry">
        <div>
          <p class="kicker">{{ contest.institution || 'Órgão em aberto' }}<span v-if="contest.year"> · {{ contest.year }}</span></p>
          <h2>
            <RouterLink class="text-decoration-none" :to="`/app/concursos/${contest.id}`">{{ contest.name }}</RouterLink>
          </h2>
          <p>{{ contest.role || 'Cargo em aberto' }} · {{ situationLabel(contest.situation) }}<span v-if="contest.archived"> · Arquivado</span></p>
          <p>{{ contest.examDate ? `Prova ${formatDate(contest.examDate)}` : 'Prova ainda sem data' }}</p>
        </div>
        <div class="d-flex flex-column align-end">
          <v-btn variant="text" @click="router.push(`/app/concursos/${contest.id}/editar`)">Editar</v-btn>
          <v-btn variant="text" @click="toggleArchive(contest.id, contest.archived)">
            {{ contest.archived ? 'Reativar' : 'Arquivar' }}
          </v-btn>
        </div>
      </article>
    </div>
    <div v-else-if="!store.loading" class="sheet pa-8 mt-4">
      <p class="mb-4">Nenhum concurso nesta lista.</p>
      <v-btn color="primary" to="/app/concursos/novo">Cadastrar o primeiro</v-btn>
    </div>
    <v-progress-linear v-if="store.loading" indeterminate class="mt-4" />
    <v-pagination v-if="store.total > pageSize" v-model="store.page" :length="pages" class="mt-6" @update:model-value="reload" />
  </div>
</template>
