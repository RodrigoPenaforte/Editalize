<script setup lang="ts">
import { onMounted, ref } from 'vue'
import { RouterLink, useRoute, useRouter } from 'vue-router'
import { ApiError } from '../../shared/api/client'
import { confirmEmail, resendConfirmation } from './api'
import { useSessionStore } from '../../app/session'

const route = useRoute()
const router = useRouter()
const session = useSessionStore()
const email = ref('')
const message = ref('')
const error = ref('')
const pending = ref(false)
const userId = typeof route.query.userId === 'string' ? route.query.userId : ''
const code = typeof route.query.code === 'string' ? route.query.code : ''

onMounted(async () => {
  if (!userId || !code) {
    return
  }

  await router.replace({ query: {} })
  pending.value = true
  try {
    await confirmEmail(userId, code)
    message.value = 'E-mail confirmado.'
    await session.load(true)
  } catch (caught) {
    error.value = caught instanceof ApiError ? caught.message : 'Não foi possível confirmar o e-mail.'
  } finally {
    pending.value = false
  }
})

async function resend() {
  error.value = ''
  message.value = ''
  pending.value = true
  try {
    const result = await resendConfirmation(email.value)
    message.value = result.message
  } catch (caught) {
    error.value = caught instanceof ApiError ? caught.message : 'Não foi possível reenviar.'
  } finally {
    pending.value = false
  }
}
</script>

<template>
  <main class="auth">
    <h1>Confirmar e-mail</h1>
    <p v-if="pending">Confirmando…</p>
    <p v-if="message">{{ message }}</p>
    <p v-if="error" class="form-error">{{ error }}</p>
    <form @submit.prevent="resend">
      <label>
        E-mail para reenvio
        <input v-model="email" type="email" autocomplete="username" required />
      </label>
      <button type="submit" :disabled="pending">Reenviar confirmação</button>
    </form>
    <p><RouterLink to="/entrar">Entrar</RouterLink></p>
  </main>
</template>
