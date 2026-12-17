# Editalize — visão do sistema

Documento de alinhamento do produto. Descreve o que a plataforma é, quem usa, como o estudo acontece e quais limites a inteligência artificial deve respeitar. A arquitetura está em [arquitetura.md](arquitetura.md).

## O que é

O Editalize é um SaaS de preparação para concursos públicos. O candidato reúne, numa só conta, o concurso, o edital, os flashcards, a revisão e o acompanhamento do próprio desempenho.

O eixo do produto é o edital daquele candidato, não um banco genérico de conteúdo. A inteligência artificial organiza e gera estudo a partir dos documentos enviados. Ela não inventa disciplina, assunto, frequência, estatística nem referência.

Quando houver fundamento, cada conteúdo gerado aponta a origem: trecho do edital, questão, gabarito ou outra fonte efetivamente consultada. O estudante consegue abrir essa origem e conferir.

## Como o estudo acontece

1. O estudante cria uma conta e cadastra um concurso.
2. Envia o edital em PDF.
3. A plataforma lê o documento e propõe disciplinas e assuntos, cada um ligado ao trecho de onde saiu.
4. O estudante confere, corrige, funde ou descarta essa proposta. A estrutura confirmada por ele passa a ser a base daquele concurso.
5. Ele escolhe uma disciplina ou um assunto e pede flashcards. A geração usa só o que está fundamentado nessa base e registra a origem de cada card.
6. Ele revisa os cards. O resultado de cada revisão entra no histórico e no desempenho.

Numa etapa seguinte, o mesmo concurso recebe provas anteriores e gabaritos. As questões são ligadas aos assuntos do edital somente quando o texto sustenta essa ligação. A incidência é a contagem das provas efetivamente processadas. Prova que não foi enviada não vira “assunto pouco cobrado”. Questão sem correspondência segura fica sem assunto, ou marcada para conferência.

Uma retificação de edital entra como novo documento do mesmo concurso. O histórico já estudado permanece até o estudante decidir o que fazer com ele.

## Quem usa

**Visitante.** Vê a proposta e os planos e cria uma conta de estudante. Não acessa concursos, documentos nem o painel administrativo.

**Estudante.** Dono dos próprios dados. Cadastra concursos, envia editais, provas e gabaritos, ajusta a estrutura extraída, gera e revisa flashcards e consulta histórico e desempenho. Não vê dados de outra conta, não altera preço, cota, papel nem o estado da assinatura.

**Estudante em plano pago.** O mesmo estudante, com cota maior ou com os recursos previstos no plano. O plano é um direito concedido pelo backend.

**Proprietário da plataforma.** Único perfil administrativo. Gerencia usuários, consulta o uso, administra planos, verifica assinaturas e pagamentos e acompanha os processamentos. Esse papel não nasce no cadastro público e não pode ser assumido pelo próprio estudante.

A inteligência artificial não é um usuário. Ela executa a pedido de quem tem permissão, dentro da cota e limitada aos documentos daquela conta.

## Planos e limites

O modelo é freemium. A conta gratuita usa uma quantidade limitada de recursos. Ao atingir o limite, a operação é recusada e a plataforma oferece conhecer os planos pagos.

Os limites cobrem geração de flashcards, processamento de documentos e uso de inteligência artificial. Quem decide e aplica o limite é o backend. O que a tela mostra não autoriza o uso. Alterar um identificador de plano, repetir um pedido ou esconder um botão não aumenta a cota.

O consumo conta o trabalho efetivamente aceito. Uma geração que falha não debita cota como se o estudo tivesse sido entregue. Uma repetição acidental de um pedido já concluído não debita de novo.

Preço, plano e status de pagamento só mudam por um fluxo autorizado: confirmação do pagamento ou ação do proprietário. O estudante não grava esses dados por conta própria.

## Os dois ambientes

**Área do estudante.** Concursos, editais, provas, flashcards, histórico e desempenho da própria conta.

**Painel do proprietário.** Usuários, consumo, planos, assinaturas, pagamentos e processos do sistema. O acesso exige o papel de proprietário já concedido.

## O que entra primeiro

O primeiro ciclo fecha a preparação a partir do edital:

- Conta e autenticação de estudante.
- Cadastro público que nunca cria administrador.
- Concursos do próprio usuário.
- Upload do edital, extração de disciplinas e assuntos com o trecho de origem, e conferência humana antes de gerar estudo.
- Flashcards por disciplina ou assunto, com origem quando houver fundamento.
- Revisão, histórico básico e desempenho simples.
- Planos e cotas aplicados no backend, com convite aos planos pagos quando a cota acaba.
- Painel mínimo do proprietário: usuários, consumo, planos e estado dos processamentos.
- Isolamento entre contas, proteção dos arquivos e um caminho para o estudante excluir ou exportar os próprios dados.

A geração recusa completar lacuna com conhecimento solto e recusa publicar frequência que não tenha sido contada nos documentos.

## O que fica para depois

- Provas anteriores, gabaritos, vínculo entre questão e assunto, e incidência histórica.
- Retificação de edital com comparação de versões e decisão sobre os cards já gerados.
- Simulados.
- Análise de questões além da incidência.
- Recomendações do que estudar a seguir.
- Outras ferramentas de estudo além do flashcard.
- Métricas comerciais, operação de pagamento mais completa e acompanhamento fino do custo de inteligência artificial.
- Mais tipos de cota, time, cupom ou período de teste, se o início for apenas grátis e pago.

## Regras que a operação deve respeitar

**Fonte.** Disciplina, assunto, card, incidência e referência só aparecem como fato quando existe fonte consultada. Leitura incerta fica para o estudante conferir.

**Estrutura confirmada.** A leitura do PDF é uma proposta. O que o estudante confirma é a base oficial daquele concurso. A inteligência artificial não redefine sozinha o que ele já confirmou.

**Isolamento.** Concurso, arquivo, card, revisão e métrica pertencem a uma conta. Um identificador de outra pessoa não devolve nem altera esses dados. Documento enviado não é compartilhado com outros estudantes nem reutilizado como material de treino comum.

**Documento real.** Edital longo, anexo, tabela, retificação e PDF só de imagem são casos previstos. “Não consegui ler” é diferente de “li e esse assunto não está no documento”. Prova e gabarito só geram incidência quando o pareamento entre eles é seguro.

**Pedido malicioso no texto.** O PDF ou o pedido do estudante podem tentar desviar a geração, pedir dado de outra conta ou exigir uma estatística inventada. A geração continua restrita ao concurso e aos documentos daquela conta, e a saída continua sujeita à regra da fonte.

**Abuso.** Upload e geração têm custo. Cada plano tem limite, e uma rajada de chamadas de uma única conta não pode esgotar o processamento das demais.

**LGPD.** Conta e documentos de estudo têm finalidade clara. O acesso é do titular e, no que for necessário para operar o serviço, do proprietário. Depois que o titular pede a remoção, arquivo e conteúdo gerado deixam de ser utilizáveis, salvo guarda que a lei exija e que será explicitada à parte, como registro de pagamento.

## Arquitetura

Stack, módulos, banco, autenticação, integração com inteligência artificial e a ordem de evolução estão em [arquitetura.md](arquitetura.md). O plano de segurança está em [seguranca.md](seguranca.md). O cadastro e a sessão já implementados estão em [autenticacao.md](autenticacao.md).
