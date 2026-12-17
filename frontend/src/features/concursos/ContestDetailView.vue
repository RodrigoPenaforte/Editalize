<script setup lang="ts">
import { onMounted, ref } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { ApiError } from '../../shared/api/client'
import { archiveContest, deleteContest, fetchContest, reactivateContest, type ContestDetails } from './api'
import { formatDate, situationLabel } from './labels'

const route = useRoute()
const router = useRouter()
const contest = ref<ContestDetails | null>(null)
const loading = ref(true)
const message = ref('')
const confirmDelete = ref(false)
const working = ref(false)

async function load() {
  loading.value = true
  message.value = ''
  try {
    contest.value = await fetchContest(String(route.params.id))
  } catch (error) {
    contest.value = null
    message.value = error instanceof ApiError ? error.message : 'Não foi possível abrir o concurso.'
  } finally {
    loading.value = false
  }
}

async function toggleArchive() {
  if (!contest.value) {
    return
  }

  working.value = true
  message.value = ''
  try {
    if (contest.value.archived) {
      await reactivateContest(contest.value.id)
    } else {
      await archiveContest(contest.value.id)
    }
    await load()
  } catch (error) {
    message.value = error instanceof ApiError ? error.message : 'Não foi possível atualizar o concurso.'
  } finally {
    working.value = false
  }
}

async function remove() {
  if (!contest.value) {
    return
  }

  working.value = true
  message.value = ''
  try {
    await deleteContest(contest.value.id)
    await router.push('/app/concursos')
  } catch (error) {
    message.value = error instanceof ApiError ? error.message : 'Não foi possível excluir o concurso.'
    confirmDelete.value = false
  } finally {
    working.value = false
  }
}

onMounted(load)
</script>

<template>
  <div>
    <v-progress-linear v-if="loading" indeterminate />
    <v-alert v-else-if="!contest" type="error">{{ message || 'Concurso não encontrado.' }}</v-alert>
    <template v-else>
      <p class="kicker">{{ situationLabel(contest.situation) }}<span v-if="contest.archived"> · Arquivado</span></p>
      <div class="d-flex flex-wrap align-end justify-space-between ga-4 mb-6">
        <h1 class="text-h3 mb-0">{{ contest.name }}</h1>
        <div class="d-flex flex-wrap ga-2">
          <v-btn color="primary" :to="`/app/concursos/${contest.id}/editar`">Editar</v-btn>
          <v-btn variant="text" :loading="working" @click="toggleArchive">{{ contest.archived ? 'Reativar' : 'Arquivar' }}</v-btn>
          <v-btn variant="text" color="error" @click="confirmDelete = true">Excluir</v-btn>
        </div>
      </div>
      <v-alert v-if="message" type="warning" class="mb-4">{{ message }}</v-alert>
      <v-row>
        <v-col cols="12" md="7">
          <dl class="facts">
            <dt>Órgão</dt>
            <dd>{{ contest.institution || 'Ainda não informado' }}</dd>
            <dt>Banca</dt>
            <dd>{{ contest.board || 'Ainda não informada' }}</dd>
            <dt>Cargo</dt>
            <dd>{{ contest.role || 'Ainda não informado' }}</dd>
            <dt>Região</dt>
            <dd>{{ contest.region || 'Ainda não informada' }}</dd>
            <dt>Ano</dt>
            <dd>{{ contest.year || 'Ainda não informado' }}</dd>
            <dt>Prova</dt>
            <dd>{{ formatDate(contest.examDate) }}</dd>
          </dl>
          <p class="mt-6 mb-0">{{ contest.notes || 'Sem observações.' }}</p>
        </v-col>
        <v-col cols="12" md="5">
          <div class="sheet pa-5">
            <p class="kicker">Nesta prova</p>
            <p class="mb-2">Edital e documentos — nenhum enviado.</p>
            <p class="mb-2">Disciplinas e assuntos — ainda não identificados.</p>
            <p class="mb-2">Provas anteriores — nenhuma associada.</p>
            <p class="mb-0">Desempenho — aparece depois dos estudos.</p>
          </div>
        </v-col>
      </v-row>
    </template>

    <v-dialog v-model="confirmDelete" max-width="28rem">
      <v-card title="Excluir concurso">
        <v-card-text>
          A exclusão só acontece se não houver edital, prova ou flashcard associado. Se houver, o concurso permanece e pode ser arquivado.
        </v-card-text>
        <v-card-actions>
          <v-spacer />
          <v-btn variant="text" @click="confirmDelete = false">Cancelar</v-btn>
          <v-btn color="error" :loading="working" @click="remove">Excluir</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>
  </div>
</template>
