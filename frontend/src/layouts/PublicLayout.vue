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
  <v-app>
    <v-app-bar flat height="72" border>
      <v-container class="d-flex align-center px-4">
        <RouterLink to="/" class="mark">Editalize</RouterLink>
        <v-spacer />
        <template v-if="session.isAuthenticated">
          <v-btn to="/app" variant="text">Estudos</v-btn>
          <v-btn variant="text" @click="logout">Sair</v-btn>
        </template>
        <template v-else>
          <v-btn to="/entrar" variant="text">Entrar</v-btn>
          <v-btn to="/cadastrar" color="primary" variant="flat" class="ml-2">Criar conta</v-btn>
        </template>
      </v-container>
    </v-app-bar>
    <v-main>
      <RouterView />
    </v-main>
  </v-app>
</template>
