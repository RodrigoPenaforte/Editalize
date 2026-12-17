<script setup lang="ts">
import { RouterLink, RouterView, useRouter } from 'vue-router'
import { useSessionStore } from '../app/session'

const session = useSessionStore()
const router = useRouter()

async function logout() {
  await session.logout()
  await router.push('/')
}
</script>

<template>
  <div class="layout">
    <header>
      <strong>Editalize</strong>
      <nav>
        <RouterLink to="/">Início</RouterLink>
        <RouterLink to="/planos">Planos</RouterLink>
        <RouterLink v-if="!session.isAuthenticated" to="/entrar">Entrar</RouterLink>
        <RouterLink v-if="!session.isAuthenticated" to="/cadastrar">Cadastrar</RouterLink>
        <RouterLink v-if="session.isAuthenticated" to="/app">Estudante</RouterLink>
        <button v-if="session.isAuthenticated" type="button" @click="logout">Sair</button>
      </nav>
    </header>
    <RouterView />
  </div>
</template>
