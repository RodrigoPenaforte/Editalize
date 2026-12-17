<script setup lang="ts">
import { computed, ref } from 'vue'
import { RouterLink, useRoute, useRouter } from 'vue-router'
import { ApiError } from '../../shared/api/client'
import { loginAccount } from './api'
import { useSessionStore } from '../../app/session'

const route = useRoute()
const router = useRouter()
const session = useSessionStore()
const email = ref('')
const password = ref('')
const error = ref('')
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

async function submit() {
  error.value = ''
  pending.value = true
  try {
    const result = await loginAccount(email.value, password.value)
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
    error.value = caught instanceof ApiError ? caught.message : 'Não foi possível entrar.'
  } finally {
    pending.value = false
  }
}
</script>

<template>
  <main class="auth">
    <h1>Entrar</h1>
    <p v-if="notice" class="form-error">{{ notice }}</p>
    <form @submit.prevent="submit">
      <label>
        E-mail
        <input v-model="email" type="email" autocomplete="username" required />
      </label>
      <label>
        Senha
        <input v-model="password" type="password" autocomplete="current-password" required />
      </label>
      <p v-if="error" class="form-error">{{ error }}</p>
      <button type="submit" :disabled="pending">Entrar</button>
    </form>
    <p><a href="/api/auth/google?returnUrl=/app">Continuar com Google</a></p>
    <p>
      <RouterLink to="/cadastrar">Criar conta</RouterLink>
      ·
      <RouterLink to="/recuperar-senha">Esqueci a senha</RouterLink>
    </p>
  </main>
</template>
