<script setup lang="ts">
import { ref } from 'vue'
import { RouterLink, useRoute, useRouter } from 'vue-router'
import { ApiError } from '../../shared/api/client'
import PasswordField from '../../shared/PasswordField.vue'
import { resetPassword } from './api'

const route = useRoute()
const router = useRouter()
const password = ref('')
const passwordConfirmation = ref('')
const error = ref('')
const pending = ref(false)
const userId = typeof route.query.userId === 'string' ? route.query.userId : ''
const code = typeof route.query.code === 'string' ? route.query.code : ''

if (code) {
  router.replace({ query: { userId } })
}

async function submit() {
  error.value = ''
  pending.value = true
  try {
    await resetPassword(userId, code, password.value, passwordConfirmation.value)
    password.value = ''
    passwordConfirmation.value = ''
    await router.push('/entrar')
  } catch (caught) {
    error.value = caught instanceof ApiError
      ? Object.values(caught.errors).flat().join(' ') || caught.message
      : 'Não foi possível redefinir a senha.'
  } finally {
    pending.value = false
  }
}
</script>

<template>
  <main class="auth-sheet">
    <p class="kicker">Conta</p>
    <h1>Nova senha</h1>
    <v-form @submit.prevent="submit">
      <PasswordField v-model="password" label="Senha" autocomplete="new-password" />
      <PasswordField v-model="passwordConfirmation" label="Confirmação da senha" autocomplete="new-password" />
      <v-alert v-if="error" type="error" class="mb-4">{{ error }}</v-alert>
      <v-btn color="primary" type="submit" :loading="pending" block>Salvar senha</v-btn>
    </v-form>
    <p class="mt-6 mb-0"><RouterLink to="/entrar">Voltar</RouterLink></p>
  </main>
</template>
