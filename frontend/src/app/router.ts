import { createRouter, createWebHistory } from 'vue-router'
import PublicLayout from '../layouts/PublicLayout.vue'
import StudentLayout from '../layouts/StudentLayout.vue'
import AdminLayout from '../layouts/AdminLayout.vue'
import InicioView from '../features/inicio/InicioView.vue'
import LoginView from '../features/auth/LoginView.vue'
import RegisterView from '../features/auth/RegisterView.vue'
import ForgotPasswordView from '../features/auth/ForgotPasswordView.vue'
import ResetPasswordView from '../features/auth/ResetPasswordView.vue'
import ConfirmEmailView from '../features/auth/ConfirmEmailView.vue'
import PlanosView from '../features/planos/PlanosView.vue'
import PainelView from '../features/painel/PainelView.vue'
import ConcursosView from '../features/concursos/ConcursosView.vue'
import FlashcardsView from '../features/flashcards/FlashcardsView.vue'
import DashboardView from '../features/admin/DashboardView.vue'
import UsersView from '../features/admin/UsersView.vue'
import UserDetailView from '../features/admin/UserDetailView.vue'
import MfaSetupView from '../features/admin/MfaSetupView.vue'
import MfaLoginView from '../features/auth/MfaLoginView.vue'
import { useSessionStore } from './session'

const router = createRouter({
  history: createWebHistory(),
  routes: [
    {
      path: '/',
      component: PublicLayout,
      children: [
        { path: '', name: 'inicio', component: InicioView },
        { path: 'entrar', name: 'entrar', component: LoginView, meta: { guest: true } },
        { path: 'entrar/verificacao', name: 'mfa-login', component: MfaLoginView },
        { path: 'cadastrar', name: 'cadastrar', component: RegisterView, meta: { guest: true } },
        { path: 'recuperar-senha', name: 'recuperar-senha', component: ForgotPasswordView, meta: { guest: true } },
        { path: 'redefinir-senha', name: 'redefinir-senha', component: ResetPasswordView },
        { path: 'confirmar-email', name: 'confirmar-email', component: ConfirmEmailView },
        { path: 'planos', name: 'planos', component: PlanosView },
      ],
    },
    {
      path: '/app',
      component: StudentLayout,
      meta: { requiresAuth: true },
      children: [
        { path: '', name: 'painel', component: PainelView },
        { path: 'concursos', name: 'concursos', component: ConcursosView },
        { path: 'flashcards', name: 'flashcards', component: FlashcardsView },
      ],
    },
    {
      path: '/admin',
      component: AdminLayout,
      meta: { requiresOwner: true },
      children: [
        { path: '', name: 'admin', component: DashboardView },
        { path: 'usuarios', name: 'admin-usuarios', component: UsersView },
        { path: 'usuarios/:id', name: 'admin-usuario', component: UserDetailView },
        { path: 'seguranca', name: 'admin-mfa', component: MfaSetupView },
      ],
    },
  ],
})

router.beforeEach(async (to) => {
  const session = useSessionStore()
  await session.load()

  if (to.meta.requiresOwner) {
    if (!session.isAuthenticated) {
      return { name: 'entrar', query: { returnUrl: to.fullPath } }
    }

    if (!session.isOwner) {
      return { name: 'painel' }
    }

    if (!session.mfaReady && to.name !== 'admin-mfa') {
      return { name: 'admin-mfa' }
    }
  }

  if (to.meta.requiresAuth && !session.isAuthenticated) {
    return { name: 'entrar', query: { returnUrl: to.fullPath } }
  }

  if (to.meta.guest && session.isAuthenticated) {
    if (session.isOwner && !session.mfaReady) {
      return { name: 'admin-mfa' }
    }

    return { name: session.isOwner ? 'admin' : 'painel' }
  }
})

export default router
