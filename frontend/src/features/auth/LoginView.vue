<script setup lang="ts">
import { computed, ref } from 'vue'
import { RouterLink, useRoute, useRouter } from 'vue-router'
import { ApiError } from '../../shared/api/client'
import PasswordField from '../../shared/PasswordField.vue'
import { loginAccount } from './api'
import { emailProblems, fieldErrors } from './rules'
import { useSessionStore } from '../../app/session'

const route = useRoute()
const router = useRouter()
const session = useSessionStore()
const email = ref('')
const password = ref('')
const error = ref('')
const emailErrors = ref<string[]>([])
const passwordErrors = ref<string[]>([])
const pending = ref(false)

const googleErrors: Record<string, string> = {
  cancelado: 'A autenticação com o Google foi cancelada.',
  'conta-existente': 'Já existe uma conta com este e-mail. Entre com a senha e associe o Google em seguida.',
  falha: 'Não foi possível entrar com o Google.',
  'google-indisponivel': 'O login com Google ainda não está configurado neste ambiente.',
}

const notice = computed(() => {
  const code = route.query.erro
  return typeof code === 'string' ? googleErrors[code] ?? '' : ''
})

function safeReturn(): string {
  const value = route.query.returnUrl
  if (typeof value === 'string' && value.startsWith('/') && !value.startsWith('//')) {
    return value
  }

  return '/app'
}

function validate(): boolean {
  emailErrors.value = emailProblems(email.value)
  passwordErrors.value = password.value ? [] : ['Informe a senha.']
  return emailErrors.value.length + passwordErrors.value.length === 0
}

async function submit() {
  error.value = ''
  if (!validate()) {
    return
  }

  pending.value = true
  try {
    const result = await loginAccount(email.value.trim(), password.value)
    if ('mfaRequired' in result) {
      await router.push({ name: 'mfa-login' })
      return
    }

    session.setUser(result)
    await session.load(true)
    if (session.isOwner && !session.mfaReady) {
      await router.push({ name: 'admin-mfa' })
      return
    }

    await router.push(session.isOwner ? '/admin' : safeReturn())
  } catch (caught) {
    if (!(caught instanceof ApiError)) {
      error.value = 'Não foi possível entrar.'
      return
    }

    emailErrors.value = fieldErrors(caught.errors, 'email')
    passwordErrors.value = fieldErrors(caught.errors, 'password')
    error.value = emailErrors.value.length + passwordErrors.value.length === 0 ? caught.message : ''
  } finally {
    pending.value = false
  }
}
</script>

<template>
  <main class="auth-sheet">
    <p class="kicker">Conta</p>
    <h1>Entrar</h1>
    <p class="lede">A preparação continua de onde você parou.</p>
    <v-alert v-if="notice" type="warning" class="mb-4">{{ notice }}</v-alert>
    <v-form novalidate @submit.prevent="submit">
      <v-text-field v-model="email" label="E-mail" type="email" autocomplete="username" :error-messages="emailErrors" />
      <PasswordField v-model="password" label="Senha" autocomplete="current-password" :error-messages="passwordErrors" />
      <v-alert v-if="error" type="error" class="mb-4">{{ error }}</v-alert>
      <v-btn color="primary" type="submit" :loading="pending" block>Entrar</v-btn>
    </v-form>
    <p class="auth-links">
      <a href="/api/auth/google?returnUrl=/app">Continuar com Google</a>
      <RouterLink to="/recuperar-senha">Esqueci a senha</RouterLink>
      <RouterLink to="/cadastrar">Criar conta</RouterLink>
    </p>
  </main>
</template>
