<script setup lang="ts">
import { ref } from 'vue'
import { RouterLink, useRoute, useRouter } from 'vue-router'
import { ApiError } from '../../shared/api/client'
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
  <main class="auth">
    <h1>Nova senha</h1>
    <form @submit.prevent="submit">
      <label>
        Senha
        <input v-model="password" type="password" autocomplete="new-password" required />
      </label>
      <label>
        Confirmação da senha
        <input v-model="passwordConfirmation" type="password" autocomplete="new-password" required />
      </label>
      <p v-if="error" class="form-error">{{ error }}</p>
      <button type="submit" :disabled="pending">Salvar senha</button>
    </form>
    <p><RouterLink to="/entrar">Voltar</RouterLink></p>
  </main>
</template>
