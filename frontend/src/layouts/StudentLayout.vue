<script setup lang="ts">
import { RouterLink, RouterView, useRoute, useRouter } from 'vue-router'
import { csrfToken, ensureCsrf } from '../shared/api/client'
import { useSessionStore } from '../app/session'

const session = useSessionStore()
const router = useRouter()
const route = useRoute()

async function logout() {
  await session.logout()
  await router.push('/')
}

async function prepareGoogleLink(event: Event) {
  event.preventDefault()
  const form = event.target
  if (!(form instanceof HTMLFormElement)) {
    return
  }

  await ensureCsrf()
  const token = csrfToken()
  if (!token) {
    return
  }

  const field = form.elements.namedItem('__RequestVerificationToken')
  if (field instanceof HTMLInputElement) {
    field.value = token
  }

  form.submit()
}
</script>

<template>
  <div class="layout">
    <header>
      <strong>Área do estudante</strong>
      <nav>
        <RouterLink to="/app">Painel</RouterLink>
        <RouterLink to="/app/concursos">Concursos</RouterLink>
        <RouterLink to="/app/flashcards">Flashcards</RouterLink>
        <button type="button" @click="logout">Sair</button>
      </nav>
    </header>
    <p v-if="session.user && !session.user.emailConfirmed" class="banner">
      Confirme o e-mail {{ session.user.email }} para liberar os estudos nas próximas etapas.
      <RouterLink to="/confirmar-email">Reenviar</RouterLink>
    </p>
    <p v-if="route.query.vinculo === 'ok'" class="banner">Conta do Google associada.</p>
    <p v-if="session.user" class="banner">
      {{ session.user.name }}
      <form method="post" action="/api/auth/google/vincular" @submit="prepareGoogleLink">
        <input type="hidden" name="__RequestVerificationToken" value="" />
        <button type="submit">Associar Google</button>
      </form>
    </p>
    <RouterView />
  </div>
</template>
