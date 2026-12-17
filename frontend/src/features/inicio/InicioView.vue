<script setup lang="ts">
import { ref } from 'vue'
import { getLiveHealth } from '../../shared/api/client'

const status = ref('Ainda não verificado.')

async function checkApi() {
  status.value = 'Consultando a API...'
  try {
    const ok = await getLiveHealth()
    status.value = ok ? 'A API respondeu em /health/live.' : 'A API não respondeu.'
  } catch {
    status.value = 'Não foi possível falar com a API. Ela precisa estar em http://localhost:5080.'
  }
}
</script>

<template>
  <main>
    <h1>Editalize</h1>
    <p>Estrutura inicial da preparação para concursos. As funcionalidades ainda não foram implementadas.</p>
    <button type="button" @click="checkApi">Verificar API</button>
    <p>{{ status }}</p>
  </main>
</template>
