<script setup lang="ts">
import { ref } from 'vue'
import { RouterLink } from 'vue-router'
import { ApiError } from '../../shared/api/client'
import { registerAccount } from './api'

const name = ref('')
const email = ref('')
const password = ref('')
const passwordConfirmation = ref('')
const message = ref('')
const error = ref('')
const pending = ref(false)

async function submit() {
  message.value = ''
  error.value = ''
  pending.value = true
  try {
    const result = await registerAccount({
      name: name.value,
      email: email.value,
      password: password.value,
      passwordConfirmation: passwordConfirmation.value,
    })
    message.value = result.message
    password.value = ''
    passwordConfirmation.value = ''
  } catch (caught) {
    error.value = caught instanceof ApiError
      ? Object.values(caught.errors).flat().join(' ') || caught.message
      : 'Não foi possível cadastrar.'
  } finally {
    pending.value = false
  }
}
</script>

<template>
  <main class="auth">
    <h1>Criar conta</h1>
    <form @submit.prevent="submit">
      <label>
        Nome
        <input v-model="name" autocomplete="name" required />
      </label>
      <label>
        E-mail
        <input v-model="email" type="email" autocomplete="username" required />
      </label>
      <label>
        Senha
        <input v-model="password" type="password" autocomplete="new-password" required />
      </label>
      <label>
        Confirmação da senha
        <input v-model="passwordConfirmation" type="password" autocomplete="new-password" required />
      </label>
      <p v-if="error" class="form-error">{{ error }}</p>
      <p v-if="message">{{ message }}</p>
      <button type="submit" :disabled="pending">Cadastrar</button>
    </form>
    <p><RouterLink to="/entrar">Já tenho conta</RouterLink></p>
  </main>
</template>
