<script setup lang="ts">
import { ref } from 'vue'
import { RouterLink, useRouter } from 'vue-router'
import { ApiError } from '../../shared/api/client'
import { completeMfa } from './api'
import { useSessionStore } from '../../app/session'

const router = useRouter()
const session = useSessionStore()
const code = ref('')
const recovery = ref(false)
const error = ref('')
const pending = ref(false)

async function submit() {
  error.value = ''
  pending.value = true
  try {
    session.setUser(await completeMfa(code.value, recovery.value))
    await session.load(true)
    await router.push({ name: 'admin' })
  } catch (caught) {
    error.value = caught instanceof ApiError ? caught.message : 'Não foi possível validar o código.'
  } finally {
    pending.value = false
  }
}
</script>

<template>
  <main class="auth-sheet">
    <p class="kicker">Conta</p>
    <h1>Verificação</h1>
    <p>Informe o código do aplicativo autenticador.</p>
    <v-form @submit.prevent="submit">
      <v-text-field v-model="code" :label="recovery ? 'Código de recuperação' : 'Código de 6 dígitos'" autocomplete="one-time-code" />
      <v-checkbox v-model="recovery" label="Usar um código de recuperação" hide-details class="mb-4" />
      <v-alert v-if="error" type="error" class="mb-4">{{ error }}</v-alert>
      <v-btn color="primary" type="submit" :loading="pending" block>Continuar</v-btn>
    </v-form>
    <p class="mt-6 mb-0"><RouterLink to="/entrar">Voltar</RouterLink></p>
  </main>
</template>
