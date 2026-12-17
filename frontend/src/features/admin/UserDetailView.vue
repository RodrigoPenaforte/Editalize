<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { useRoute } from 'vue-router'
import { ApiError } from '../../shared/api/client'
import { changeAccount, fetchUser, type AdminUserDetail } from './api'

const route = useRoute()
const user = ref<AdminUserDetail | null>(null)
const error = ref('')
const dialog = ref(false)
const pending = ref(false)
const suspended = computed(() => user.value?.accountStatus === 'Suspended')

async function load() {
  error.value = ''
  try {
    user.value = await fetchUser(String(route.params.id))
  } catch {
    error.value = 'Não foi possível consultar a conta.'
  }
}

async function confirm() {
  if (!user.value) {
    return
  }

  pending.value = true
  error.value = ''
  try {
    await changeAccount(user.value.id, !suspended.value)
    dialog.value = false
    await load()
  } catch (caught) {
    error.value = caught instanceof ApiError ? caught.message : 'Não foi possível alterar a conta.'
    dialog.value = false
  } finally {
    pending.value = false
  }
}

onMounted(load)
</script>

<template>
  <div>
    <h1 class="text-h5 mb-4">Conta</h1>
    <v-alert v-if="error" type="error" variant="tonal" class="mb-4">{{ error }}</v-alert>
    <v-card v-if="user" max-width="720">
      <v-card-text>
        <p><strong>Nome:</strong> {{ user.name }}</p>
        <p><strong>E-mail:</strong> {{ user.email }}</p>
        <p><strong>Cadastro:</strong> {{ new Date(user.createdAt).toLocaleString('pt-BR') }}</p>
        <p><strong>E-mail confirmado:</strong> {{ user.emailConfirmed ? 'Sim' : 'Não' }}</p>
        <p><strong>Estado:</strong> {{ suspended ? 'Suspensa' : 'Ativa' }}</p>
        <p><strong>Papel:</strong> {{ user.roles.join(', ') }}</p>
        <p><strong>Plano:</strong> {{ user.planCode ?? '—' }}</p>
        <p><strong>Uso:</strong> O uso ainda não é registrado nesta etapa.</p>
      </v-card-text>
      <v-card-actions>
        <v-btn :color="suspended ? 'primary' : 'error'" @click="dialog = true">
          {{ suspended ? 'Reativar' : 'Suspender' }}
        </v-btn>
      </v-card-actions>
    </v-card>
    <v-dialog v-model="dialog" max-width="420">
      <v-card>
        <v-card-title>{{ suspended ? 'Reativar conta' : 'Suspender conta' }}</v-card-title>
        <v-card-text>
          {{ suspended ? 'A conta volta a seguir as regras normais de autenticação.' : 'A conta perde as sessões atuais e não consegue entrar enquanto estiver suspensa.' }}
        </v-card-text>
        <v-card-actions>
          <v-spacer />
          <v-btn variant="text" @click="dialog = false">Cancelar</v-btn>
          <v-btn color="primary" :loading="pending" @click="confirm">Confirmar</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>
  </div>
</template>
