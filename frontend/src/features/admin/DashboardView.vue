<script setup lang="ts">
import { onMounted, ref } from 'vue'
import { fetchSummary, type AdminSummary } from './api'

const summary = ref<AdminSummary | null>(null)
const error = ref('')

onMounted(async () => {
  try {
    summary.value = await fetchSummary()
  } catch {
    error.value = 'Não foi possível carregar o resumo.'
  }
})
</script>

<template>
  <div>
    <h1 class="text-h5 mb-4">Visão geral</h1>
    <v-alert v-if="error" type="error" variant="tonal">{{ error }}</v-alert>
    <v-row>
      <v-col cols="12" sm="6" md="4">
        <v-card>
          <v-card-title>Contas</v-card-title>
          <v-card-text class="text-h4">{{ summary?.users ?? '—' }}</v-card-text>
        </v-card>
      </v-col>
      <v-col cols="12" sm="6" md="4">
        <v-card>
          <v-card-title>Suspensas</v-card-title>
          <v-card-text class="text-h4">{{ summary?.suspended ?? '—' }}</v-card-text>
        </v-card>
      </v-col>
      <v-col cols="12" md="4">
        <v-card>
          <v-card-title>Uso</v-card-title>
          <v-card-text>O consumo de recursos ainda não é registrado nesta etapa.</v-card-text>
        </v-card>
      </v-col>
    </v-row>
  </div>
</template>
