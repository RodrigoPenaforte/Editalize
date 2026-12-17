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
  theme: {
    defaultTheme: 'editalize',
    themes: {
      editalize: {
        dark: false,
        colors: {
          primary: '#1c1917',
          secondary: '#57534e',
          background: '#fafaf9',
          surface: '#ffffff',
          error: '#b91c1c',
        },
      },
    },
  },
})
