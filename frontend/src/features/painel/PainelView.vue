<script setup lang="ts">
import { useSessionStore } from '../../app/session'

const session = useSessionStore()
</script>

<template>
  <div>
    <p class="kicker">Painel</p>
    <h1 class="text-h3 mb-3">{{ session.user?.name || 'Seus estudos' }}</h1>
    <p class="lede mb-6">Os concursos desta conta ficam separados. O próximo passo é escolher a prova.</p>
    <v-btn color="primary" to="/app/concursos">Abrir concursos</v-btn>
  </div>
</template>
