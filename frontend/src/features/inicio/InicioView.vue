<template>
  <v-container class="py-12" style="max-width: 68rem">
    <p class="kicker">Preparação para concursos</p>
    <h1 class="text-h2 mb-4" style="max-width: 16ch">O edital vira o seu plano de estudo.</h1>
    <p class="lede mb-8">
      Cada prova fica na sua conta. Você cadastra o concurso agora. O edital, as disciplinas e os cards entram ligados a essa prova.
    </p>
    <div class="d-flex flex-wrap ga-3">
      <v-btn color="primary" size="large" to="/cadastrar">Começar</v-btn>
      <v-btn size="large" variant="text" to="/entrar">Já tenho conta</v-btn>
    </div>
    <div class="steps">
      <div>
        <span>01</span>
        <strong>O concurso</strong>
        <p>Nome, órgão, cargo e a data da prova, se você já souber.</p>
      </div>
      <div>
        <span>02</span>
        <strong>O edital</strong>
        <p>O documento dessa prova, quando o envio estiver disponível.</p>
      </div>
      <div>
        <span>03</span>
        <strong>O estudo</strong>
        <p>Cards e revisão a partir do que você confirmou, não de um modelo genérico.</p>
      </div>
    </div>
  </v-container>
</template>
