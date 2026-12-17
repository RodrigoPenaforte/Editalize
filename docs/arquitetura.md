# Editalize — arquitetura

Decisões técnicas do monólito modular. A visão de produto está em [sistema.md](sistema.md). O detalhe de autenticação, ameaças, arquivos, IA, cota, segredos e LGPD está em [seguranca.md](seguranca.md). A estrutura da solução e o cadastro com sessão já estão no código; o passo a passo para testar está em [autenticacao.md](autenticacao.md). O restante deste documento continua como desenho.

A stack é ASP.NET Core na LTS vigente, Vue 3 com TypeScript, Microsoft SQL Server, Entity Framework Core com o provedor `Microsoft.EntityFrameworkCore.SqlServer` e ASP.NET Core Identity. O banco local chama-se `EditalizeDb`, na instância de SQL Server já instalada na máquina, e é administrado pelo SQL Server Management Studio. A connection string fica em variável de ambiente ou no user-secrets. Ferramenta extra só aparece na seção de ferramentas, com o motivo de entrar.

## 1. Arquitetura geral

O navegador fala só com a API, na mesma origem (`/api` atrás do mesmo domínio do frontend). O cookie de sessão não atravessa outro site. O worker não recebe tráfego público: lê jobs no SQL Server, busca o arquivo, chama o provedor de LLM e grava o resultado.

```mermaid
flowchart TB
  estudante[Estudante]
  proprietario[Proprietario]
  spa[Vue_SPA]
  api[API_ASP_NET_Core]
  worker[Worker]
  sql[(SQL_Server)]
  arquivos[Arquivos_do_usuario]
  llm[Provedor_LLM]
  email[Envio_de_email]
  google[Google]

  estudante --> spa
  proprietario --> spa
  spa --> api
  api --> google
  api --> email
  api --> sql
  api --> arquivos
  worker --> sql
  worker --> arquivos
  worker --> llm
```

A API atende autenticação, consultas e o enfileiramento. Extração de PDF e geração de flashcards rodam no worker, porque duram tempo demais para uma requisição HTTP e não podem morrer quando a API reinicia. Continua sendo o mesmo código e o mesmo banco. Não é microsserviço: não há rede entre módulos nem banco separado.

Alternativa: hospedar o worker dentro da API com `BackgroundService`. Serve para desenvolvimento. Em publicação, o processo separado evita perder um edital no meio da leitura quando o site é reciclado.

## 2. Módulos e camadas

Dos doze domínios considerados, seis viram módulo. O restante entra em outro módulo, vira infraestrutura ou fica para uma versão seguinte. Contexto demais para um fluxo só (conta, concurso, edital, card, cota) criaria transação distribuída sem ganho de negócio.

| Domínio considerado | Decisão |
|---|---|
| Identity & Access | Módulo Identity |
| User Management | Dentro de Identity. Perfil ainda é nome e preferências leves; um segundo contexto de usuário duplicaria o agregado |
| Exams e Content | Um módulo, Concursos. Disciplina e assunto são o conteúdo daquele edital, não um catálogo global |
| Documents | Módulo de apoio. Guarda arquivo, texto e job. Não decide o que é disciplina |
| Flashcards e Study | Um módulo, Flashcards, no MVP. Revisão e desempenho são o histórico desses cards. Study só se separa quando existir estudo que não seja flashcard |
| Question Analysis | Fronteira reservada. Não entra no MVP |
| AI Integration | Não é contexto. É adaptador atrás de porta definida por quem usa |
| Subscription & Usage | Módulo Subscription |
| Administration | Não é contexto. São consultas e comandos de outros módulos, expostos só na área administrativa |
| Security & Audit | Módulo Audit, só append-only. Não guarda regra de negócio |

```mermaid
flowchart LR
  api[API_e_Worker]
  identity[Identity]
  concursos[Concursos]
  documents[Documents]
  flashcards[Flashcards]
  subscription[Subscription]
  audit[Audit]
  llm[Adaptador_LLM]

  api --> identity
  api --> concursos
  api --> documents
  api --> flashcards
  api --> subscription
  api --> audit
  api --> llm

  concursos -.->|porta de texto do PDF| documents
  concursos -.->|porta de cota| subscription
  flashcards -.->|porta de geracao| llm
  flashcards -.->|porta de cota| subscription
  documents -.->|porta de cota| subscription
```

A seta contínua é referência de projeto: só a API e o worker conhecem os módulos, para orquestrar. A seta tracejada é uma porta. Concursos pede o texto das páginas de um documento sem referenciar o projeto Documents. A implementação é ligada na composição, na inicialização da API. O mesmo vale para cota e para o LLM.

Nenhum módulo referencia o domínio de outro. Integração é por identificador (`ContestId`, `DocumentId`, `UserId`) e por DTO de aplicação.

Cada módulo se organiza nas mesmas quatro pastas lógicas:

- **Domain.** Entidades, objetos de valor, regras e eventos. Não conhece EF Core, HTTP nem SDK de LLM.
- **Application.** Casos de uso, DTOs e portas (`IQuotaGate`, `ITextExtractor`, `IFlashcardGenerator`). Uma operação de um módulo é uma transação.
- **Infrastructure.** EF Core, Identity, disco, PDF, cliente HTTP do LLM e e-mail. Implementa as portas. Não é chamada pelo domínio.
- **API.** Rotas, autenticação e tradução de erro HTTP. Não decide cota, posse de recurso nem formato de flashcard.
- **Worker.** O mesmo caso de uso de aplicação, disparado por um job. Também não tem regra própria.

Orquestrações que cruzam módulos ficam na API e no worker, numa lista curta:

1. Cadastro cria o usuário e a assinatura do plano gratuito.
2. Conclusão da geração grava os cards e confirma o consumo da cota.
3. Exclusão de conta apaga dados em todos os módulos e o arquivo no armazenamento.

Alternativa mais rígida: três projetos por módulo (Domain, Application, Infrastructure), para o compilador impedir o domínio de enxergar o EF Core. São cerca de quinze projetos antes da primeira tela. A proposta fica em um projeto por módulo, com pastas Domain, Application e Infrastructure, tipos de infraestrutura `internal`, e um teste de arquitetura que quebra o build se o domínio referenciar infraestrutura. Se esse teste se mostrar fraco, os assemblies são separados.

Não entram agora MediatR, AutoMapper nem um kernel compartilhado cheio de helpers. Casos de uso são classes comuns. Mapeamento é manual. O compartilhado leva só tipos técnicos mínimos: identificador, relógio, usuário corrente e resultado de operação.

## 3. Contextos delimitados

**Identity.** Conta, senha, confirmação de e-mail, login Google, sessão, papel e perfil de exibição. O cadastro público grava somente o papel Student. Não existe endpoint de promoção a Owner no MVP. O primeiro proprietário nasce por um comando de linha, com e-mail e senha vindos do ambiente, e o comando recusa rodar se já houver um Owner.

**Concursos.** Concurso, edital vinculado a um documento, disciplinas e assuntos. A leitura automática nasce como proposta. Só o que o estudante confirma vira base de geração. A inteligência artificial não reescreve item já confirmado.

**Documents.** Bytes do PDF, páginas de texto, método de extração (camada de texto ou OCR) e fila de processamento. Falha de leitura fica registrada como falha. Não vira “assunto inexistente”.

**Flashcards.** Pedido de geração, cards, origem de cada card e tentativas de revisão. Desempenho do MVP é consulta sobre essas tentativas, não uma tabela paralela de métricas.

**Subscription.** Planos, limites, assinatura e livro de consumo. É a única fonte de preço, plano e saldo. Os outros módulos perguntam se podem consumir um recurso por uma porta; não leem a tabela de planos.

**Audit.** Registro de ações relevantes: login, troca de plano, exclusão de conta, acesso administrativo e falha de autorização. Sem corpo de documento, sem senha e sem prompt completo.

**Fora do MVP, com fronteira já definida.** Questões: prova, questão, gabarito e incidência, apoiadas no assunto confirmado e no texto do Documents. Study como módulo próprio, quando surgir simulado ou outra atividade além do card.

## 4. Pastas e projetos

```text
Editalize/
  src/
    Editalize.Api/
    Editalize.Worker/
    Editalize.Shared.Kernel/
    Modules/
      Identity/
      Concursos/
      Documents/
      Flashcards/
      Subscription/
      Audit/
  tests/
    Architecture/
    Modules/
    Api/
  frontend/
    src/
      app/                  router, sessao, cliente HTTP
      shared/               componentes usados por varias features
      layouts/              PublicLayout, StudentLayout, AdminLayout
      features/
        auth/
        painel/
        concursos/          concurso, edital, disciplina e assunto
        flashcards/         geracao, revisao, historico e desempenho
        planos/
        admin/
```

Um repositório só. O contrato entre Vue e API muda junto. Dois repositórios seriam a alternativa se outra equipe fosse dona do frontend.

No frontend, página é o alvo da rota. Componente fica na feature que o usa. `shared` só recebe o que já apareceu em mais de uma feature. Serviço de feature é um wrapper HTTP, sem regra de cota e sem regra de posse. Pinia guarda a sessão obtida de `GET /api/me` e, no máximo, um espelho do saldo para exibir. Concurso, card e desempenho vêm da API em cada tela. Um cache global desses dados ficaria velho e vazaria entre contas no mesmo navegador.

Rotas públicas: entrada, cadastro, confirmação de e-mail, recuperação de senha e a vitrine de planos. Rotas `/app` exigem estudante autenticado e usam `StudentLayout`. Rotas `/admin` exigem Owner e usam `AdminLayout`. O guard do Vue Router só evita uma tela inútil. Quem autoriza é a API.

Editais e disciplinas ficam dentro de `features/concursos` porque são o mesmo fluxo. Desempenho fica em `features/flashcards` porque, no MVP, é o histórico da revisão. O painel administrativo não é um conjunto de botões escondidos na área do estudante.

## 5. Entidades e relacionamentos

Um banco SQL Server, `EditalizeDb`, com seis schemas (`identity`, `concursos`, `documents`, `flashcards`, `subscription`, `audit`). Chave estrangeira dentro do schema. Entre schemas, só o identificador, conferido na aplicação. Cada tabela de dado de estudante carrega `UserId`, para a consulta de posse ser direta.

Identificador é `uniqueidentifier`, gerado na aplicação, para a URL não ser sequencial. Data é `datetimeoffset`. Texto longo e metadado são `nvarchar(max)`, e trecho de citação não entra em índice. Hash SHA-256 é `binary(32)`. Flag é `bit`. E-mail único usa índice com collation que não diferencia maiúsculas. O edital ativo de cada concurso é um índice único filtrado. `UserId` e `ContestId` repetidos para a consulta de posse ficam com `ON DELETE NO ACTION`, porque o SQL Server recusa várias cascatas até a mesma tabela. A exclusão da conta continua no caso de uso.

`READ COMMITTED SNAPSHOT` fica ligado em `EditalizeDb`. Leitura não bloqueia quem grava. A posse do dado continua no caso de uso. Não há Row-Level Security no lugar desse filtro: o worker não tem sessão HTTP.

No desenvolvimento, a connection string local usa autenticação do Windows quando a instância permitir: `Server=localhost;Database=EditalizeDb;Trusted_Connection=True;TrustServerCertificate=True`. Login SQL, se for o caso, fica só no user-secrets. Em publicação, a conexão usa `Encrypt=True` com certificado válido. `TrustServerCertificate` não sai da máquina local. O SSMS inspeciona, confere schema e tira backup. A estrutura nasce e muda só por migration.

```mermaid
erDiagram
  USER ||--o| PROFILE : possui
  USER ||--o{ SESSION : abre
  USER ||--o| SUBSCRIPTION : assina
  PLAN ||--o{ PLAN_LIMIT : define
  PLAN ||--o{ SUBSCRIPTION : oferece
  SUBSCRIPTION ||--o{ USAGE : consome

  USER ||--o{ CONTEST : cadastra
  CONTEST ||--o{ EDITAL : versiona
  EDITAL }o--|| DOCUMENT : aponta
  CONTEST ||--o{ DISCIPLINE : contem
  DISCIPLINE ||--o{ SUBJECT : contem
  SUBJECT ||--o{ SUBJECT_SOURCE : fundamenta
  SUBJECT_SOURCE }o--|| DOCUMENT_PAGE : cita

  DOCUMENT ||--o{ DOCUMENT_PAGE : paginas
  DOCUMENT ||--o{ PROCESSING_JOB : processa

  SUBJECT ||--o{ GENERATION_JOB : gera
  GENERATION_JOB ||--o{ FLASHCARD : produz
  FLASHCARD ||--o{ FLASHCARD_SOURCE : cita
  FLASHCARD ||--o{ REVIEW_ATTEMPT : revisa
```

Identidade usa as tabelas do ASP.NET Core Identity (usuário, papel, login externo, token de e-mail e de senha), mais perfil e sessão.

Concursos: `Contest`, `Edital` (versão ligada a um `DocumentId`, uma delas ativa), `Discipline`, `Subject` e `SubjectSource` (documento, página e trecho). Disciplina e assunto têm estado `Proposed`, `Confirmed` ou `Rejected`.

Documents: `Document` (nome original, chave interna opaca, hash, tamanho, tipo), `DocumentPage` e `ProcessingJob`.

Flashcards: `GenerationJob`, `Flashcard`, `FlashcardSource` e `ReviewAttempt` (acerto ou erro, data). Card só é criado para assunto `Confirmed`, e só permanece se o trecho citado existir no texto da página.

Subscription: `Plan`, `PlanLimit` (recurso, quantidade, período), `Subscription` (`Manual` agora, `Gateway` depois, com referência externa) e `Usage` (reserva, confirmado ou liberado, com chave de idempotência).

Audit: `AuditLog` (ator, ação, tipo, identificador, data, metadado enxuto).

Prova, questão, gabarito e incidência não entram na primeira migration. Quando entrarem, moram num módulo Questoes e apontam para `Subject` e `Document` por identificador. Incidência será contagem dessas linhas, com a lista de provas que entraram na conta.

Migrations ficam na pasta de persistência de cada módulo, uma por mudança, com histórico do EF no schema daquele módulo. Desenvolvimento pode aplicar ao subir. Publicação aplica uma vez, antes do processo novo receber tráfego. Transação normal é um caso de uso e um `SaveChanges`. As três orquestrações da seção 2 usam uma transação do SQL Server compartilhada entre os contextos envolvidos. A reserva da cota nasce antes do trabalho e só confirma na mesma transação que grava o resultado. Falha libera a reserva. A mesma chave de idempotência não debita duas vezes.

Isolamento: os casos de uso do estudante recebem o `UserId` da sessão e filtram por ele. Não há leitura por identificador sem o dono. Consultas administrativas são outros métodos, em outros endpoints, com política de Owner. O worker não tem HTTP; o `UserId` vem da linha do job, gravada quando o estudante autenticado pediu o processamento. Filtro global do EF ligado ao `HttpContext` fica de fora, porque o worker não tem esse contexto e um filtro implícito esconderia a posse em vez de torná-la visível no caso de uso.

Exclusão de conta apaga arquivos, concursos, cards, sessões e usuário. Auditoria guarda o fato da exclusão, sem dados pessoais. Assinatura pode ficar anonimizada se a guarda de pagamento for exigida depois. Não há soft delete geral.

## 6. Autenticação e autorização

Sessão por cookie do Identity: `HttpOnly`, `Secure` em HTTPS, `SameSite=Lax`. No HTTP local o cookie não usa o prefixo `__Host-` nem `Secure`. O identificador de sessão dentro do cookie é opaco; o servidor guarda só o hash. Cada requisição confere se a sessão existe, não expirou e não foi revogada. Troca de senha revoga as sessões daquela conta na hora. O frontend não guarda senha nem papel no armazenamento do navegador. Ele espelha o que `GET /api/auth/me` devolve.

Alternativa: JWT no header. Exige refresh token, e qualquer cópia acessível ao JavaScript amplia o dano de XSS. Cookie HttpOnly combina com o Identity e com a sessão revogável.

```mermaid
sequenceDiagram
  participant spa as Vue
  participant api as API
  participant id as Identity
  participant sub as Subscription

  spa->>api: Cadastrar email e senha
  api->>id: Criar usuario com papel Student
  api->>sub: Assinar plano gratuito
  api->>spa: Pedir confirmacao de email
  spa->>api: Entrar
  api->>id: Validar senha e sessao
  api->>spa: Cookie de sessao
  spa->>api: GET /api/auth/me
  api->>spa: Usuario, papel e email confirmado
```

Confirmação de e-mail será obrigatória nas rotas de estudo. Nesta etapa a pessoa entra mesmo sem confirmar, para conseguir pedir outro e-mail. Recuperação de senha usa token de uso único do Identity. Login Google cria estudante novo ou entra numa conta já ligada ao provedor. E-mail coincidente não associa contas sozinho; a associação pede uma sessão já autenticada. Conta Google com e-mail verificado entra com e-mail confirmado. Cadastro público e Google gravam somente o papel Student. O plano gratuito do diagrama entra com o módulo de assinatura.

Papéis: `Student` e `Owner`. O corpo do cadastro não tem campo de papel. Se alguém enviar um, a API ignora. Bloqueio por tentativas falhas fica ligado.

Autorização em três camadas, todas no servidor:

- Política nas rotas: estudante autenticado, ou Owner na área `/api/admin`.
- Caso de uso: o identificador do recurso tem de pertencer à sessão.
- Teste de convenção: endpoint administrativo sem política de Owner falha o build. Teste de API: um estudante não lê o concurso de outro nem chama rota administrativa.

O guard do Vue e o botão escondido não entram nessa conta.

## 7. Segurança

O quadro abaixo é o resumo. MFA do Owner, cookie `__Host-`, rota autenticada por padrão, reserva atômica da cota, isolamento do worker e login Google iniciado na API estão detalhados em [seguranca.md](seguranca.md).

| Risco | Mecanismo |
|---|---|
| Rota administrativa | Prefixo `/api/admin`, política Owner, sem endpoint de promover usuário |
| Identificador na URL | `UserId` da sessão em toda leitura e escrita do estudante |
| Elevação de privilégio | Papel definido no servidor; seed do Owner fora do HTTP |
| Chave de API | Variável de ambiente ou user-secrets; o frontend não recebe chave de LLM nem de banco |
| Preço e plano | Valores lidos da tabela `Plan`. O cliente não envia preço nem status |
| Pagamento forjado | No MVP só o Owner muda assinatura. No gateway futuro, webhook com assinatura verificada, valor igual ao do plano e chave de idempotência |
| Cupom | Fora do MVP. Quando existir, a regra mora em Subscription, com uso único no banco |
| Abuso do gratuito | Cota no banco, confirmação de e-mail, lockout e limitador de taxa nativo do ASP.NET por usuário e IP |
| Prompt injection | Texto do PDF é dado, não instrução. Saída em JSON. Trecho citado tem de existir na página. Sem ferramentas que leiam outra conta |
| XSS | Escape padrão do Vue, sem HTML cru vindo do modelo, Content-Security-Policy, cookie HttpOnly |
| CSRF | SameSite no cookie e antiforgery nas operações que alteram estado |
| SQL Injection | Consultas do EF Core parametrizadas. SQL manual, se existir, só com parâmetro |
| Upload | Só PDF, conferido pelos bytes iniciais, tamanho máximo no servidor, nome interno gerado, arquivo fora da pasta pública, download só depois da checagem de posse |
| Segredo no Git | Segredo fora do arquivo commitado; auditoria de pacote no restore e no npm |
| Banco | Login da aplicação só com leitura e escrita, sem alterar estrutura; outro login só para migration; TLS; instância sem exposição pública |
| Vazamento entre usuários | Portas por conta, jobs com o `UserId` de quem pediu, log sem texto integral de edital |

A cota é a trava do recurso caro (documento e LLM), e ela está no SQL Server, então vale para todas as instâncias. O limitador em memória é complementar e, com uma instância, basta. Se a API for replicada, a contagem de taxa passa para o banco. Redis só entra se essa contagem no SQL Server aparecer como gargalo.

LGPD: a finalidade do documento é o estudo daquela conta. Texto de edital enviado a um LLM externo é transferência a um subprocessador; o adaptador deixa isso localizado num único lugar, e o provedor pode ser trocado. Exportação e exclusão são casos de uso da própria pessoa. Log não carrega senha, cookie, chave nem o PDF. Backup do SQL Server é cifrado, com restore ensaiado. Em publicação, o repouso do banco usa TDE ou a criptografia do disco da instância. Arquivo segue a mesma política de retenção da conta. O que a lei obrigar a guardar (pagamento, quando existir) fica anonimizado e separado do material de estudo.

## 8. Inteligência artificial e documentos

O upload grava o arquivo e um job. A API responde que o documento está em processamento. O worker faz o resto.

1. Tenta a camada de texto do PDF, página a página.
2. Se a página não tiver texto, marca que precisa de OCR e extrai com OCR. PDF criptografado ou ilegível termina em falha explícita.
3. Grava `DocumentPage`.
4. Um segundo job, no módulo Concursos, pede disciplinas e assuntos em lotes de páginas. Cada item só é persistido se o trecho devolvido existir na página correspondente. O estado inicial é `Proposed`.
5. O estudante confirma, edita, funde ou rejeita. Geração usa apenas `Confirmed` e apenas os trechos daquelas `SubjectSource`.
6. O worker pede os cards. Cada card passa pelo mesmo verificador de citação. Card sem trecho localizado é descartado. Se nenhum sobreviver, o job falha e a reserva da cota é liberada.
7. Revisão e desempenho não chamam LLM.

Essa recuperação por trecho já vinculado ao assunto é o RAG do MVP. O edital inteiro não volta ao modelo a cada geração. Banco vetorial não entra agora, porque o assunto confirmado já aponta páginas. Se a análise de provas precisar de similaridade, a busca fica no SQL Server já instalado. Não entra outro produto de banco.

O domínio pede “extrair programa” ou “gerar cards” por uma porta. A infraestrutura monta o prompt, chama um cliente HTTP compatível com a API de chat mais comum e valida o JSON. O primeiro adaptador cobre vários provedores pela configuração, sem vazar o SDK deles para Application. Trocar de provedor é trocar a implementação registrada e a chave. Os módulos de concurso e flashcard permanecem.

Modelo local é a alternativa quando o texto do edital não puder sair do ambiente. A porta é a mesma.

## 9. Ferramentas complementares

**PdfPig, no MVP.** Lê a camada de texto e a página, em .NET puro, sem processo nativo. É a base da citação. Não resolve PDF escaneado.

**Tesseract, no MVP.** OCR local para o edital escaneado, comum em concurso. A desvantagem é o binário nativo no worker e a qualidade inferior à de um OCR de nuvem. OCR de nuvem fica como troca futura da mesma porta, se a qualidade local não bastar.

**Armazenamento com porta `IFileStorage`, no MVP.** Implementação em disco no primeiro ambiente, se o disco for persistente e tiver backup. Implementação compatível com S3 quando o servidor não tiver disco durável. O banco guarda metadado, não o PDF. O arquivo é servido pela API, depois da autorização. URL assinada é otimização posterior, se o tamanho dos downloads pesar na API.

**Fila no SQL Server com `UPDLOCK`, `READPAST` e `ROWLOCK`, no MVP.** O worker trava a próxima linha livre e ignora a que outro processo já segurou. Job com tentativa, erro e idempotência, sem RabbitMQ. A desvantagem é que o polling não tem o ferramental de um broker. O volume do MVP é o de editais por usuário. RabbitMQ só se essa tabela virar contenção medida.

**Serilog, no MVP.** Log estruturado com id de correlação do job, em console e arquivo. A dependência a mais se paga porque falha de extração sem log estruturado não se diagnostica. Servidor de busca de log fica para quando alguém precisar consultar produção com frequência.

**Limitador de taxa, health check e OpenAPI nativos, no MVP.** Sem biblioteca extra. Swagger ou Scalar apenas em desenvolvimento.

**FluentValidation, no MVP.** Regras de entrada fora do domínio. DataAnnotations é a alternativa mais pobre para validação condicional.

**xUnit e `WebApplicationFactory`, no MVP.** Unidade para regra de domínio e para o verificador de citação. Teste de API para autorização, isolamento, cota e idempotência. A integração usa outro banco da mesma instância, `EditalizeTests`, com connection string própria nos user-secrets. `EditalizeDb` não é apagado por teste. A instância local não é substituída por contêiner.

**Teste de arquitetura (NetArchTest), no MVP.** Protege a regra de que o domínio não referencia infraestrutura e de que um módulo não referencia outro. É o que permite um projeto por módulo sem perder a fronteira.

**Auditoria de pacotes do NuGet e do npm, no MVP.** Já vem no restore e no npm. Scanner à parte fica para o pipeline, quando o repositório remoto existir.

**Envio de e-mail por porta, no MVP.** Em desenvolvimento, o link de confirmação vai para o log. Na publicação, um SMTP. O fornecedor não fica amarrado ao domínio.

**Fora do MVP.** Gateway de pagamento, busca por similaridade no SQL Server, OCR de nuvem, antivírus no upload, observabilidade distribuída, cache Redis e orquestrador de contêineres. Cupom fica fora, junto com o pagamento. O banco de desenvolvimento não vai para Docker.

Não entram, por falta de necessidade atual: microsserviços, Kubernetes, RabbitMQ, Redis, MediatR e AutoMapper.

## 10. Evolução por etapas

**Etapa 1. Base.** Solução, Identity com Student e Owner, sessão, e-mail, Google, auditoria mínima, plano gratuito e a porta de cota.

**Etapa 2. Edital.** Upload, fila, extração, OCR, proposta de disciplinas e assuntos com citação, e a conferência humana.

**Etapa 3. Estudo.** Geração de flashcards fundamentados, revisão, histórico, desempenho simples e bloqueio ao estourar a cota, com a tela dos planos pagos. Assinatura paga ainda é concedida pelo Owner.

**Etapa 4. Administração.** Usuários, consumo, planos e estado dos jobs. Continua sem endpoint de autopromoção.

**Etapa 5. Cobrança.** Gateway atrás da porta já prevista. Webhook assinado. O estudante muda de plano só por esse retorno.

**Etapa 6. Provas.** Módulo Questoes, pareamento com gabarito, vínculo com assunto só quando o texto sustentar, incidência sobre as provas processadas. Busca por similaridade no SQL Server entra se a busca por trecho exato não bastar.

**Etapa 7. Depois do produto atual.** Retificação com comparação de versões, simulados, análise de questão além da incidência, recomendação e a extração do módulo Study.

Cada etapa preserva as portas desta arquitetura. Nenhuma delas exige quebrar o monólito.
