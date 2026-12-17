<script setup lang="ts">
import { ref } from 'vue'
import { RouterLink } from 'vue-router'
import { ApiError } from '../../shared/api/client'
import PasswordField from '../../shared/PasswordField.vue'
import { registerAccount } from './api'
import { confirmationProblems, emailProblems, fieldErrors, passwordProblems } from './rules'

const name = ref('')
const email = ref('')
const password = ref('')
const passwordConfirmation = ref('')
const message = ref('')
const error = ref('')
const nameErrors = ref<string[]>([])
const emailErrors = ref<string[]>([])
const passwordErrors = ref<string[]>([])
const confirmationErrors = ref<string[]>([])
const pending = ref(false)

function validate(): boolean {
  nameErrors.value = name.value.trim().length === 0
    ? ['Informe o nome.']
    : name.value.trim().length < 2
      ? ['O nome precisa ter pelo menos 2 caracteres.']
      : []
  emailErrors.value = emailProblems(email.value)
  passwordErrors.value = passwordProblems(password.value)
  confirmationErrors.value = confirmationProblems(password.value, passwordConfirmation.value)
  return nameErrors.value.length + emailErrors.value.length + passwordErrors.value.length + confirmationErrors.value.length === 0
}

async function submit() {
  message.value = ''
  error.value = ''
  if (!validate()) {
    return
  }

  pending.value = true
  try {
    const result = await registerAccount({
      name: name.value.trim(),
      email: email.value.trim(),
      password: password.value,
      passwordConfirmation: passwordConfirmation.value,
    })
    message.value = result.message
    password.value = ''
    passwordConfirmation.value = ''
  } catch (caught) {
    if (!(caught instanceof ApiError)) {
      error.value = 'Não foi possível concluir o cadastro.'
      return
    }

    nameErrors.value = fieldErrors(caught.errors, 'name')
    emailErrors.value = fieldErrors(caught.errors, 'email')
    passwordErrors.value = fieldErrors(caught.errors, 'password')
    confirmationErrors.value = fieldErrors(caught.errors, 'passwordConfirmation')
    const shown = nameErrors.value.length + emailErrors.value.length + passwordErrors.value.length + confirmationErrors.value.length
    error.value = shown === 0 ? caught.message : ''
  } finally {
    pending.value = false
  }
}
</script>

<template>
  <main class="auth-sheet">
    <p class="kicker">Conta</p>
    <h1>Criar conta</h1>
    <p class="lede">O plano gratuito entra junto. Você confirma o e-mail e começa pelo seu concurso.</p>
    <v-form novalidate @submit.prevent="submit">
      <v-text-field v-model="name" label="Nome" autocomplete="name" :error-messages="nameErrors" />
      <v-text-field v-model="email" label="E-mail" type="email" autocomplete="username" :error-messages="emailErrors" />
      <PasswordField
        v-model="password"
        label="Senha"
        autocomplete="new-password"
        hint="8 caracteres, com maiúscula, minúscula, número e um símbolo como @ ou #."
        :error-messages="passwordErrors"
      />
      <PasswordField
        v-model="passwordConfirmation"
        label="Confirmação da senha"
        autocomplete="new-password"
        :error-messages="confirmationErrors"
      />
      <v-alert v-if="error" type="error" class="mb-4">{{ error }}</v-alert>
      <v-alert v-if="message" type="success" class="mb-4">{{ message }}</v-alert>
      <v-btn color="primary" type="submit" :loading="pending" block>Cadastrar</v-btn>
    </v-form>
    <p class="auth-links"><RouterLink to="/entrar">Já tenho conta</RouterLink></p>
  </main>
</template>
