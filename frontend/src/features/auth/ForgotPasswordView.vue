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
  <main class="auth-sheet">
    <p class="kicker">Conta</p>
    <h1>Recuperar senha</h1>
    <v-form @submit.prevent="submit">
      <v-text-field v-model="email" label="E-mail" type="email" autocomplete="username" />
      <v-alert v-if="error" type="error" class="mb-4">{{ error }}</v-alert>
      <v-alert v-if="message" type="success" class="mb-4">{{ message }}</v-alert>
      <v-btn color="primary" type="submit" :loading="pending" block>Enviar instruções</v-btn>
    </v-form>
    <p class="mt-6 mb-0"><RouterLink to="/entrar">Voltar</RouterLink></p>
  </main>
</template>
