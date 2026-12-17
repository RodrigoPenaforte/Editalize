<script setup lang="ts">
import { computed, ref } from 'vue'
import { RouterView, useRouter } from 'vue-router'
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

const later = [
  ['Planos', 'mdi-card-account-details'],
  ['Assinaturas', 'mdi-cash'],
  ['Concursos', 'mdi-file-document'],
  ['Monitoramento da IA', 'mdi-robot'],
  ['Estatísticas', 'mdi-chart-line'],
  ['Consumo', 'mdi-gauge'],
  ['Auditoria', 'mdi-shield-search'],
]

async function logout() {
  await session.logout()
  await router.push({ name: 'entrar' })
}
</script>

<template>
  <v-app>
    <v-navigation-drawer v-model="open" :permanent="mdAndUp">
      <v-list-item title="Editalize" subtitle="Administração" prepend-icon="mdi-shield-account" />
      <v-divider />
      <v-list nav>
        <v-list-item to="/admin" title="Visão geral" prepend-icon="mdi-view-dashboard" />
        <v-list-item to="/admin/usuarios" title="Usuários" prepend-icon="mdi-account-group" />
        <v-list-subheader>Próximos módulos</v-list-subheader>
        <v-list-item
          v-for="item in later"
          :key="item[0]"
          :title="item[0]"
          :prepend-icon="item[1]"
          disabled
        />
      </v-list>
    </v-navigation-drawer>
    <v-app-bar flat border>
      <v-app-bar-nav-icon v-if="!mdAndUp" @click="drawer = !drawer" />
      <v-app-bar-title>Painel administrativo</v-app-bar-title>
      <v-spacer />
      <span class="text-body-2 mr-4 d-none d-sm-inline">{{ session.user?.email }}</span>
      <v-btn variant="text" @click="logout">Sair</v-btn>
    </v-app-bar>
    <v-main>
      <v-container>
        <RouterView />
      </v-container>
    </v-main>
  </v-app>
</template>
