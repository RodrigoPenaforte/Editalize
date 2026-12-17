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
  <main class="auth">
    <h1>Verificação em duas etapas</h1>
    <p>Informe o código do aplicativo autenticador.</p>
    <form @submit.prevent="submit">
      <label>
        {{ recovery ? 'Código de recuperação' : 'Código de 6 dígitos' }}
        <input v-model="code" autocomplete="one-time-code" required />
      </label>
      <label class="check">
        <input v-model="recovery" type="checkbox" />
        Usar um código de recuperação
      </label>
      <p v-if="error" class="form-error">{{ error }}</p>
      <button type="submit" :disabled="pending">Continuar</button>
    </form>
    <p><RouterLink to="/entrar">Voltar</RouterLink></p>
  </main>
</template>
