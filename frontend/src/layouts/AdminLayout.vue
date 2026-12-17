<script setup lang="ts">
import { computed, ref } from 'vue'
import { RouterLink, RouterView, useRouter } from 'vue-router'
import { useDisplay } from 'vuetify'
import { useSessionStore } from '../app/session'

const session = useSessionStore()
const router = useRouter()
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
  await router.push({ name: 'entrar' })
}
</script>

<template>
  <v-app>
    <v-navigation-drawer v-model="open" :permanent="mdAndUp" width="240">
      <div class="pa-5">
        <RouterLink to="/admin" class="mark">Editalize</RouterLink>
        <p class="kicker mt-3 mb-0">Administração</p>
      </div>
      <v-list nav density="comfortable" class="px-3">
        <v-list-item to="/admin" exact title="Visão geral" />
        <v-list-item to="/admin/usuarios" title="Usuários" />
        <v-list-item to="/admin/seguranca" title="Segurança" />
      </v-list>
      <template #append>
        <div class="pa-4">
          <p class="text-caption mb-1">{{ session.user?.email }}</p>
          <v-btn variant="text" class="px-0" @click="logout">Sair</v-btn>
        </div>
      </template>
    </v-navigation-drawer>
    <v-app-bar v-if="!mdAndUp" flat border density="compact">
      <v-app-bar-nav-icon @click="drawer = !drawer" />
      <span class="mark">Editalize</span>
    </v-app-bar>
    <v-main>
      <v-container class="py-8" style="max-width: 72rem">
        <RouterView />
      </v-container>
    </v-main>
  </v-app>
</template>
