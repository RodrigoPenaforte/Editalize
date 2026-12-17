<script setup lang="ts">
import { onMounted, ref } from 'vue'
import { useRouter } from 'vue-router'
import { fetchUsers, type AdminUser } from './api'

const router = useRouter()
const search = ref('')
const page = ref(1)
const total = ref(0)
const items = ref<AdminUser[]>([])
const loading = ref(false)
const error = ref('')
const pageSize = 20

async function load() {
  loading.value = true
  error.value = ''
  try {
    const result = await fetchUsers(search.value, page.value)
    items.value = result.items
    total.value = result.total
  } catch {
    error.value = 'Não foi possível listar os usuários.'
  } finally {
    loading.value = false
  }
}

function searchNow() {
  page.value = 1
  void load()
}

onMounted(load)
</script>

<template>
  <div>
    <h1 class="text-h5 mb-4">Usuários</h1>
    <v-row class="mb-2">
      <v-col cols="12" md="6">
        <v-text-field
          v-model="search"
          label="Pesquisar por nome ou e-mail"
          variant="outlined"
          hide-details
          @keyup.enter="searchNow"
        />
      </v-col>
      <v-col cols="12" md="auto">
        <v-btn color="primary" :loading="loading" @click="searchNow">Pesquisar</v-btn>
      </v-col>
    </v-row>
    <v-alert v-if="error" type="error" variant="tonal" class="mb-4">{{ error }}</v-alert>
    <v-table>
      <thead>
        <tr>
          <th>Nome</th>
          <th>E-mail</th>
          <th>Papel</th>
          <th>Plano</th>
          <th>Estado</th>
        </tr>
      </thead>
      <tbody>
        <tr v-if="items.length === 0">
          <td colspan="5">Nenhuma conta encontrada.</td>
        </tr>
        <tr v-for="user in items" :key="user.id" class="cursor-pointer" @click="router.push(`/admin/usuarios/${user.id}`)">
          <td>{{ user.name }}</td>
          <td>{{ user.email }}</td>
          <td>{{ user.roles.join(', ') }}</td>
          <td>{{ user.planCode ?? '—' }}</td>
          <td>{{ user.accountStatus === 'Suspended' ? 'Suspensa' : 'Ativa' }}</td>
        </tr>
      </tbody>
    </v-table>
    <v-pagination
      v-if="total > pageSize"
      v-model="page"
      :length="Math.ceil(total / pageSize)"
      class="mt-4"
      @update:model-value="load"
    />
  </div>
</template>
