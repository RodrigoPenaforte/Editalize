<script setup lang="ts">
import { computed, ref } from 'vue'
import { RouterLink, RouterView, useRoute, useRouter } from 'vue-router'
import { useDisplay } from 'vuetify'
import { useSessionStore } from '../app/session'
import { csrfToken, ensureCsrf } from '../shared/api/client'

const session = useSessionStore()
const router = useRouter()
const route = useRoute()
const { mdAndUp } = useDisplay()
const drawer = ref(false)
const open = computed({
  get: () => (mdAndUp.value ? true : drawer.value),
  set: (value: boolean) => {
    drawer.value = value
  },
})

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
  <v-app>
    <v-navigation-drawer v-model="open" :permanent="mdAndUp" width="240">
      <div class="pa-5">
        <RouterLink to="/app" class="mark">Editalize</RouterLink>
        <p class="text-caption mb-0 mt-1">{{ session.user?.name }}</p>
      </div>
      <v-list nav density="comfortable" class="px-3">
        <v-list-item to="/app" exact title="Painel" />
        <v-list-item to="/app/concursos" :active="route.path.startsWith('/app/concursos')" title="Concursos" />
        <v-list-item to="/app/encontrar" title="Encontre seu Concurso" />
        <v-list-item to="/app/flashcards" title="Flashcards" />
      </v-list>
      <template #append>
        <div class="pa-4">
          <form method="post" action="/api/auth/google/vincular" @submit="prepareGoogleLink">
            <input type="hidden" name="__RequestVerificationToken" value="" />
            <v-btn type="submit" variant="text" class="px-0">Associar Google</v-btn>
          </form>
          <v-btn variant="text" class="px-0" @click="logout">Sair</v-btn>
        </div>
      </template>
    </v-navigation-drawer>
    <v-app-bar v-if="!mdAndUp" flat border density="compact">
      <v-app-bar-nav-icon @click="drawer = !drawer" />
      <RouterLink to="/app" class="mark">Editalize</RouterLink>
    </v-app-bar>
    <v-main>
      <v-container class="py-8" style="max-width: 72rem">
        <p v-if="session.user && !session.user.emailConfirmed" class="note">
          O e-mail {{ session.user.email }} ainda não foi confirmado.
          <RouterLink to="/confirmar-email">Reenviar</RouterLink>
        </p>
        <p v-if="route.query.vinculo === 'ok'" class="note">Conta do Google associada.</p>
        <RouterView />
      </v-container>
    </v-main>
  </v-app>
</template>
