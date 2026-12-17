<script setup lang="ts">
import { ref } from 'vue'
import { RouterLink } from 'vue-router'
import { ApiError } from '../../shared/api/client'
import { forgotPassword } from './api'

const email = ref('')
const message = ref('')
const error = ref('')
const pending = ref(false)

async function submit() {
  message.value = ''
  error.value = ''
  pending.value = true
  try {
    const result = await forgotPassword(email.value)
    message.value = result.message
  } catch (caught) {
    error.value = caught instanceof ApiError ? caught.message : 'Não foi possível enviar.'
  } finally {
    pending.value = false
  }
}
</script>

<template>
  <main class="auth">
    <h1>Recuperar senha</h1>
    <form @submit.prevent="submit">
      <label>
        E-mail
        <input v-model="email" type="email" autocomplete="username" required />
      </label>
      <p v-if="error" class="form-error">{{ error }}</p>
      <p v-if="message">{{ message }}</p>
      <button type="submit" :disabled="pending">Enviar instruções</button>
    </form>
    <p><RouterLink to="/entrar">Voltar</RouterLink></p>
  </main>
</template>
