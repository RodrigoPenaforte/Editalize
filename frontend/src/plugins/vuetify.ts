import 'vuetify/styles'
import '@mdi/font/css/materialdesignicons.css'
import { createVuetify } from 'vuetify'
import { aliases, mdi } from 'vuetify/iconsets/mdi'

export const vuetify = createVuetify({
  icons: {
    defaultSet: 'mdi',
    aliases,
    sets: { mdi },
  },
  defaults: {
    VBtn: { rounded: 0, elevation: 0, class: 'text-none' },
    VCard: { rounded: 0, elevation: 0, variant: 'flat' },
    VTextField: { variant: 'underlined', color: 'primary' },
    VTextarea: { variant: 'underlined', color: 'primary' },
    VSelect: { variant: 'underlined', color: 'primary' },
    VCombobox: { variant: 'underlined', color: 'primary' },
    VChip: { rounded: 0 },
    VAlert: { rounded: 0, variant: 'tonal' },
    VSheet: { rounded: 0 },
  },
  theme: {
    defaultTheme: 'editalize',
    themes: {
      editalize: {
        dark: false,
        colors: {
          primary: '#1c3d36',
          secondary: '#8d3d2b',
          background: '#e7e1d4',
          surface: '#f4efe4',
          error: '#8d2f2f',
          info: '#2c4a5e',
          success: '#2f5d45',
          warning: '#8a5a22',
        },
      },
    },
  },
})
