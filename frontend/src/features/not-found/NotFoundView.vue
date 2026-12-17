<script setup lang="ts">
import { RouterLink } from 'vue-router'
</script>

<template>
  <v-app>
    <main class="lost">
      <RouterLink to="/" class="mark">Editalize</RouterLink>
      <div class="stage" aria-hidden="true">
        <span class="ring" />
        <span class="orbit" />
        <p class="digits">
          <span>4</span>
          <span>0</span>
          <span>4</span>
        </p>
      </div>
      <h1 class="kicker">Not found</h1>
      <p class="lede">Esse endereço não existe.</p>
      <v-btn to="/" color="primary" class="mt-2">Voltar ao início</v-btn>
    </main>
  </v-app>
</template>

<style scoped>
.lost {
  min-height: 100vh;
  display: grid;
  place-items: center;
  align-content: center;
  text-align: center;
  gap: 0.35rem;
  padding: 2rem 1rem;
  background: radial-gradient(circle at 50% 40%, #f4efe4 0, #e7e1d4 46%);
}

.stage {
  position: relative;
  width: min(18rem, 80vw);
  height: 11rem;
  display: grid;
  place-items: center;
  margin: 1.5rem 0 0.4rem;
}

.digits {
  display: flex;
  gap: 0.08em;
  margin: 0;
  font-family: Newsreader, Georgia, serif;
  font-size: clamp(6.2rem, 20vw, 8.5rem);
  font-weight: 480;
  letter-spacing: -0.05em;
  line-height: 0.8;
  color: #1c3d36;
}

.digits span {
  display: inline-block;
  animation: drift 3.4s ease-in-out infinite;
}

.digits span:nth-child(2) {
  color: #8d3d2b;
  animation-delay: -1.15s;
}

.digits span:nth-child(3) {
  animation-delay: -2.2s;
}

.ring,
.orbit {
  position: absolute;
  border-radius: 50%;
}

.ring {
  width: 9.2rem;
  height: 9.2rem;
  border: 1px solid #8d3d2b;
  animation: spin 16s linear infinite;
}

.ring::after {
  content: "";
  position: absolute;
  inset: 0.7rem;
  border: 1px dashed #1c3d36;
  border-radius: 50%;
  opacity: 0.55;
}

.orbit {
  width: 12.4rem;
  height: 12.4rem;
  animation: spin 8s linear infinite reverse;
}

.orbit::before {
  content: "";
  position: absolute;
  top: -0.2rem;
  left: 50%;
  width: 0.55rem;
  height: 0.55rem;
  margin-left: -0.27rem;
  background: #8d3d2b;
  border-radius: 50%;
}

.lede {
  margin: 0;
}

@keyframes drift {
  0%,
  100% {
    transform: translateY(0);
  }

  50% {
    transform: translateY(-16px);
  }
}

@keyframes spin {
  to {
    transform: rotate(360deg);
  }
}

@media (prefers-reduced-motion: reduce) {
  .digits span,
  .ring,
  .orbit {
    animation: none;
  }
}
</style>
