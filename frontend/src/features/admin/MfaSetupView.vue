<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import QRCode from 'qrcode'
import { useRouter } from 'vue-router'
import { ApiError } from '../../shared/api/client'
import { confirmMfaSetup, disableMfa, fetchMfaSetup, regenerateRecoveryCodes } from '../auth/api'
import { useSessionStore } from '../../app/session'

const router = useRouter()
const session = useSessionStore()
const key = ref('')
const qr = ref('')
const code = ref('')
const currentCode = ref('')
const disableCode = ref('')
const recoveryCodes = ref<string[]>([])
const password = ref('')
const error = ref('')
const pending = ref(false)
const enabled = computed(() => session.user?.mfaEnabled === true)

onMounted(async () => {
  if (enabled.value) {
    return
  }

  try {
    const setup = await fetchMfaSetup()
    key.value = setup.sharedKey
    qr.value = await QRCode.toDataURL(setup.otpAuthUri)
  } catch (caught) {
    error.value = caught instanceof ApiError ? caught.message : 'Não foi possível iniciar a configuração.'
  }
})

async function regenerate() {
  error.value = ''
  pending.value = true
  try {
    recoveryCodes.value = await regenerateRecoveryCodes(currentCode.value)
    currentCode.value = ''
  } catch (caught) {
    error.value = caught instanceof ApiError ? caught.message : 'Não foi possível gerar os códigos.'
  } finally {
    pending.value = false
  }
}

async function disable() {
  error.value = ''
  pending.value = true
  try {
    await disableMfa(password.value, disableCode.value)
    password.value = ''
    disableCode.value = ''
    await session.load(true)
    const setup = await fetchMfaSetup()
    key.value = setup.sharedKey
    qr.value = await QRCode.toDataURL(setup.otpAuthUri)
  } catch (caught) {
    error.value = caught instanceof ApiError ? caught.message : 'Não foi possível desativar o MFA.'
  } finally {
    pending.value = false
  }
}

async function submit() {
  error.value = ''
  pending.value = true
  try {
    const result = await confirmMfaSetup(code.value)
    recoveryCodes.value = result.recoveryCodes
    session.setUser(result.user)
    await session.load(true)
  } catch (caught) {
    error.value = caught instanceof ApiError ? caught.message : 'Não foi possível ativar o MFA.'
  } finally {
    pending.value = false
  }
}
</script>

<template>
  <v-row>
    <v-col cols="12" md="8">
      <h1 class="text-h5 mb-2">Configurar autenticação em duas etapas</h1>
      <p class="mb-4">O painel administrativo fica disponível depois que o aplicativo autenticador for vinculado.</p>
      <v-alert v-if="error" type="error" variant="tonal" class="mb-4">{{ error }}</v-alert>
      <template v-if="enabled && recoveryCodes.length === 0">
        <v-form class="mb-6" @submit.prevent="regenerate">
          <v-text-field v-model="currentCode" label="Código atual" variant="outlined" />
          <v-btn type="submit" color="primary" :loading="pending">Gerar novos códigos de recuperação</v-btn>
        </v-form>
        <v-form @submit.prevent="disable">
          <v-text-field v-model="password" label="Senha" type="password" variant="outlined" />
          <v-text-field v-model="disableCode" label="Código do aplicativo" variant="outlined" />
          <v-btn type="submit" color="error" :loading="pending">Desativar MFA</v-btn>
        </v-form>
      </template>
      <template v-else-if="recoveryCodes.length === 0">
        <v-img v-if="qr" :src="qr" alt="QR Code do autenticador" max-width="220" class="mb-4" />
        <v-text-field :model-value="key" label="Chave manual" readonly variant="outlined" />
        <v-form @submit.prevent="submit">
          <v-text-field v-model="code" label="Código do aplicativo" variant="outlined" required />
          <v-btn type="submit" color="primary" :loading="pending">Ativar</v-btn>
        </v-form>
      </template>
      <template v-else>
        <v-alert type="warning" variant="tonal" class="mb-4">
          Guarde estes códigos de recuperação. Eles aparecem somente agora e cada um funciona uma única vez.
        </v-alert>
        <v-list density="compact" class="mb-4">
          <v-list-item v-for="item in recoveryCodes" :key="item" :title="item" />
        </v-list>
        <v-btn color="primary" @click="router.push({ name: 'admin' })">Entrar no painel</v-btn>
      </template>
    </v-col>
  </v-row>
</template>
