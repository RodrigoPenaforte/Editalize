<script setup lang="ts">
import { ref } from 'vue'

defineProps<{
  label: string
  autocomplete?: string
  hint?: string
  errorMessages?: string[]
}>()

const model = defineModel<string>({ required: true })
const visible = ref(false)
</script>

<template>
  <v-text-field
    v-model="model"
    :label="label"
    :type="visible ? 'text' : 'password'"
    :autocomplete="autocomplete"
    :hint="hint"
    :persistent-hint="Boolean(hint)"
    :error-messages="errorMessages"
  >
    <template #append-inner>
      <v-icon
        :icon="visible ? 'mdi-eye-off' : 'mdi-eye'"
        role="button"
        tabindex="0"
        :aria-label="visible ? 'Ocultar senha' : 'Mostrar senha'"
        @click.stop="visible = !visible"
        @keydown.enter.prevent="visible = !visible"
        @keydown.space.prevent="visible = !visible"
      />
    </template>
  </v-text-field>
</template>
