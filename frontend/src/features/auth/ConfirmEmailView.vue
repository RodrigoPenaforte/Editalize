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
  <main class="auth-sheet">
    <p class="kicker">Conta</p>
    <h1>Confirmar e-mail</h1>
    <p v-if="pending">Confirmando…</p>
    <v-alert v-if="message" type="success" class="mb-4">{{ message }}</v-alert>
    <v-alert v-if="error" type="error" class="mb-4">{{ error }}</v-alert>
    <v-form @submit.prevent="resend">
      <v-text-field v-model="email" label="E-mail para reenvio" type="email" autocomplete="username" />
      <v-btn color="primary" type="submit" :loading="pending" block>Reenviar confirmação</v-btn>
    </v-form>
    <p class="mt-6 mb-0"><RouterLink to="/entrar">Entrar</RouterLink></p>
  </main>
</template>
