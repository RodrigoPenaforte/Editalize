<script setup lang="ts">
import { computed, onMounted, reactive, ref } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { ApiError } from '../../shared/api/client'
import { createContest, fetchContest, updateContest, type ContestInput } from './api'
import { regions, situations } from './labels'

const route = useRoute()
const router = useRouter()
const contestId = computed(() => typeof route.params.id === 'string' ? route.params.id : '')
const editing = computed(() => contestId.value.length > 0)
const loading = ref(false)
const saving = ref(false)
const yearChecked = ref(false)
const message = ref('')
const errors = ref<Record<string, string[]>>({})

const minimumYear = 1980
const maximumYear = new Date().getFullYear() + 5

const form = reactive({
  name: '',
  institution: '',
  board: '',
  role: '',
  region: '',
  year: '',
  examDate: '',
  notes: '',
  situation: 'Preparing',
})

function fieldError(key: string): string {
  return errors.value[key]?.[0] ?? ''
}

function onYear(value: string) {
  form.year = value.replace(/\D/g, '').slice(0, 4)
}

function yearProblem(): string {
  if (form.year.length === 0) {
    return fieldError('year')
  }

  if (form.year.length < 4) {
    return yearChecked.value ? 'Informe o ano com 4 dígitos.' : ''
  }

  const year = Number(form.year)
  if (year < minimumYear || year > maximumYear) {
    return `O ano precisa estar entre ${minimumYear} e ${maximumYear}.`
  }

  return fieldError('year')
}

function payload(): ContestInput {
  const year = form.year.trim() === '' ? null : Number(form.year)
  return {
    name: form.name.trim(),
    institution: form.institution.trim() || null,
    board: form.board.trim() || null,
    role: form.role.trim() || null,
    region: form.region.trim() || null,
    year: year !== null && Number.isFinite(year) ? year : null,
    examDate: form.examDate || null,
    notes: form.notes.trim() || null,
    situation: form.situation,
  }
}

async function load() {
  if (!editing.value) {
    return
  }

  loading.value = true
  message.value = ''
  try {
    const contest = await fetchContest(contestId.value)
    form.name = contest.name
    form.institution = contest.institution ?? ''
    form.board = contest.board ?? ''
    form.role = contest.role ?? ''
    form.region = contest.region ?? ''
    form.year = contest.year?.toString() ?? ''
    form.examDate = contest.examDate?.slice(0, 10) ?? ''
    form.notes = contest.notes ?? ''
    form.situation = contest.situation
  } catch (error) {
    message.value = error instanceof ApiError ? error.message : 'Não foi possível abrir o concurso.'
  } finally {
    loading.value = false
  }
}

async function save() {
  message.value = ''
  errors.value = {}
  yearChecked.value = true
  const yearMessage = yearProblem()
  if (yearMessage) {
    errors.value = { year: [yearMessage] }
    return
  }

  saving.value = true
  try {
    if (editing.value) {
      await updateContest(contestId.value, payload())
      await router.push(`/app/concursos/${contestId.value}`)
      return
    }

    const created = await createContest(payload())
    await router.push(`/app/concursos/${created.contest.id}`)
  } catch (error) {
    if (error instanceof ApiError) {
      errors.value = error.errors
      message.value = error.message
    } else {
      message.value = 'Não foi possível salvar o concurso.'
    }
  } finally {
    saving.value = false
  }
}

onMounted(load)
</script>

<template>
  <div style="max-width: 46rem">
    <p class="kicker">Concurso</p>
    <h1 class="text-h3 mb-2">{{ editing ? 'Editar' : 'Novo' }}</h1>
    <p class="mb-6">Preencha o que você já sabe. Banca, data da prova e observações podem ficar para depois.</p>
    <v-alert v-if="message" type="error" variant="tonal" class="mb-4">{{ message }}</v-alert>
    <v-progress-linear v-if="loading" indeterminate class="mb-4" />
    <v-form v-else @submit.prevent="save">
      <v-text-field v-model="form.name" label="Nome do concurso"  :error-messages="fieldError('name')" class="mb-2" />
      <v-row>
        <v-col cols="12" md="6">
          <v-text-field v-model="form.institution" label="Órgão ou instituição"  :error-messages="fieldError('institution')" />
        </v-col>
        <v-col cols="12" md="6">
          <v-text-field v-model="form.board" label="Banca organizadora"  hint="Opcional" persistent-hint :error-messages="fieldError('board')" />
        </v-col>
        <v-col cols="12" md="6">
          <v-text-field v-model="form.role" label="Cargo pretendido"  :error-messages="fieldError('role')" />
        </v-col>
        <v-col cols="12" md="6">
          <v-combobox v-model="form.region" :items="regions" label="Estado ou região"  :error-messages="fieldError('region')" />
        </v-col>
        <v-col cols="12" md="4">
          <v-text-field
            :model-value="form.year"
            label="Ano"
            inputmode="numeric"
            maxlength="4"
            :hint="`Opcional. De ${minimumYear} a ${maximumYear}.`"
            persistent-hint
            :error-messages="yearProblem()"
            @update:model-value="onYear"
            @blur="yearChecked = true"
          />
        </v-col>
        <v-col cols="12" md="4">
          <v-text-field v-model="form.examDate" label="Data prevista da prova" type="date"  hint="Opcional" persistent-hint :error-messages="fieldError('examDate')" />
        </v-col>
        <v-col cols="12" md="4">
          <v-select v-model="form.situation" :items="situations" label="Situação"  :error-messages="fieldError('situation')" />
        </v-col>
      </v-row>
      <v-textarea
        v-model="form.notes"
        label="Descrição ou observações"
        rows="4"
        auto-grow
        counter="2000"
        maxlength="2000"
        hint="Opcional. Até 2000 caracteres."
        persistent-hint
        :error-messages="fieldError('notes')"
        class="mt-4"
      />
      <div class="d-flex ga-2">
        <v-btn color="primary" type="submit" :loading="saving">Salvar</v-btn>
        <v-btn variant="text" to="/app/concursos">Cancelar</v-btn>
      </div>
    </v-form>
  </div>
</template>
