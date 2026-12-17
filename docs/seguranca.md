# Editalize — segurança

Plano de segurança da plataforma. Aprofunda [arquitetura.md](arquitetura.md) sem trocar o monólito, o cookie de sessão, os papéis Student e Owner, a cota no SQL Server nem a regra de que a inteligência artificial não decide negócio. A visão de produto está em [sistema.md](sistema.md). Nada disto foi implementado ainda.

Seis refinamentos entram aqui porque a arquitetura ainda não os nomeava:

- MFA por aplicativo autenticador para a conta Owner, antes de o painel existir fora da máquina local.
- Toda rota da API nasce autenticada. Anônimo é exceção marcada.
- Cookie de sessão com prefixo `__Host-` na publicação em HTTPS, na mesma origem.
- Cota por reserva atômica no banco, para dois pedidos simultâneos não passarem juntos do limite.
- Worker com usuário do sistema sem privilégio administrativo, e com teto de páginas, tempo e memória.
- Login Google começa na API. O segredo OAuth não passa pelo Vue.

## 1. Modelo de ameaças

Os bens a proteger são a conta e a senha, a sessão, os editais e as provas, o texto extraído, os flashcards, o histórico de desempenho, o plano e o saldo de cota, as chaves de LLM, banco e OAuth, e a confiança de que o card cita o documento de verdade.

Quem interage com o sistema:

- Visitante anônimo, no cadastro, no login e na vitrine de planos.
- Estudante autenticado, o agressor mais provável: a conta é gratuita e o dado valioso é o de outra conta.
- Owner, com poder de mudar plano e ver dados de outras contas.
- O PDF e o texto contido nele, que entram como dado não confiável.
- A resposta do provedor de LLM, também não confiável.
- Operador de infraestrutura, com acesso a disco, backup e variáveis de ambiente.

```mermaid
flowchart LR
  browser[Navegador]
  api[API]
  worker[Worker]
  sql[(SQL_Server)]
  arquivos[Arquivos]
  llm[Provedor_LLM]

  browser --> api
  api --> sql
  api --> arquivos
  worker --> sql
  worker --> arquivos
  worker --> llm
```

O navegador e o Vue estão fora da fronteira de confiança. Quem manda na tela também manda no JavaScript, então papel, preço e saldo guardados no Pinia não autorizam nada. A fronteira é a API. O worker está no mesmo nível de confiança da API, com uma ressalva: ele executa parser de PDF sobre arquivo de desconhecido. O SQL Server e o disco são confiáveis só enquanto a rede e o backup estiverem fechados. O LLM fica fora: recebe trecho de edital e devolve texto que ainda precisa ser verificado.

O cadastro público cria somente Student. O Owner nasce pelo comando de linha já previsto, que recusa rodar se já existir um. Não há endpoint para promover usuário.

## 2. Matriz de riscos

| Risco | Impacto | Probabilidade | Prioridade |
|---|---|---|---|
| Ler ou alterar concurso, PDF ou card de outra conta | Alto | Alta, se a posse ficar só na tela | Obrigatório no MVP |
| Tornar-se Owner pelo cadastro ou por campo da requisição | Alto | Média | Obrigatório no MVP |
| Estourar a cota com pedidos paralelos ou repetidos | Alto, pelo custo de IA | Alta | Obrigatório no MVP |
| Roubar sessão por XSS ou cookie frouxo | Alto | Média | Obrigatório no MVP |
| PDF malicioso derrubar ou comprometer o parser | Alto | Média | Obrigatório no MVP conter; isolar em contêiner na versão pública |
| Prompt injection inventar conteúdo ou pedir dado de outra conta | Alto para a confiança do produto | Alta | Obrigatório no MVP |
| Força bruta e credential stuffing no login | Médio | Alta na internet aberta | Trava e limite no MVP; CAPTCHA na versão pública |
| Owner sem segundo fator | Alto | Média | Obrigatório antes de o admin ser alcançável fora da máquina local |
| Segredo commitado no Git | Alto | Média | Obrigatório no MVP |
| CSRF com cookie de sessão | Médio | Baixa com SameSite, ainda real | Obrigatório no MVP |
| Enumeração de e-mail | Baixo | Alta | Obrigatório no MVP |
| Vazamento de edital para o provedor de LLM e retenção lá | Alto na LGPD | Alta se o modelo for externo | Combinar retenção antes de processar edital real; revisão jurídica na versão pública |
| Backup exposto | Alto | Baixa | Versão pública |
| Pagamento forjado | Alto | Baixa enquanto não houver gateway | Obrigatório no dia em que a cobrança for ligada |
| Negação de serviço por upload ou rajada | Médio | Alta | Limites no MVP; proteção de borda na versão pública |

## 3. Autenticação e autorização

A comunicação entre Vue e API continua por cookie de sessão do ASP.NET Core Identity, na mesma origem. O JavaScript não precisa ler o cookie para chamar a API, então o cookie pode ser `HttpOnly`. Com `Secure`, `SameSite=Lax`, `Path=/` e prefixo `__Host-`, o navegador recusa o cookie se alguém tentar afrouxar domínio ou servir a API em HTTP. O servidor guarda só o hash do identificador de sessão. Login gera sessão nova. Troca de senha, encerrar todas as sessões e desativação da conta revogam as sessões na hora.

JWT no `localStorage` fica de fora. O Vue teria de guardar um segredo que qualquer XSS lê, e revogar sessão exigiria uma lista de tokens à parte. O cookie HttpOnly resolve as duas coisas com o Identity.

CORS aberto não entra. Na mesma origem não há CORS. Em desenvolvimento, a lista permitida é só o endereço local do Vue. A publicação não usa `SameSite=None`.

CSRF fica em duas camadas. `SameSite=Lax` barra o POST disparado por outro site. O antiforgery do ASP.NET cobre o restante: o Vue lê um cookie não-HttpOnly só do token CSRF e o devolve num header nas operações que alteram estado. O cookie de sessão continua ilegível para o script. GET, HEAD e OPTIONS não mudam estado.

Cadastro, login, confirmação de e-mail e recuperação de senha seguem o Identity. A senha vira hash com o `PasswordHasher` atual, nunca texto e nunca log. O corpo do cadastro não tem papel, plano, `EmailConfirmed` nem `UserId`. Se vierem, são ignorados.

Login e recuperação de senha respondem a mesma mensagem e levam o mesmo tempo, exista a conta ou não. No cadastro, um e-mail que já tem conta recebe a resposta de que não pode ser cadastrado de novo. A senha do cadastro aceita números e símbolos e exige os dois, além de maiúscula, minúscula e 8 caracteres. A confirmação precisa repetir a mesma senha.

Confirmação de e-mail e redefinição de senha usam token de uso único e vida curta. O link de desenvolvimento pode ir para o log. Em publicação, o log não recebe token, senha nem cookie. Em produção, a sessão não é criada enquanto o e-mail não for confirmado. Em desenvolvimento e nos testes, a sessão ainda entra para o Mailpit e a confirmação continuarem exercitáveis. O reenvio não revela se a conta existe. Provedor de e-mail temporário é recusado no cadastro, no servidor, e a chave que libera endereço de teste não funciona em produção.

O Google é um login externo do Identity, iniciado em `/api/auth/google`. O segredo do cliente OAuth fica no servidor. E-mail do Google só vincula conta já existente se esse e-mail estiver confirmado. Conta nova por Google entra como Student, com e-mail confirmado apenas quando o Google afirma que verificou. Nunca entra como Owner.

Tentativas excessivas: bloqueio temporário do Identity por conta e limite de taxa nativo por IP e por e-mail nos endpoints de entrada, cadastro e recuperação. O bloqueio é temporário porque um atacante também pode usá-lo para travar a conta de outra pessoa; a pessoa recebe um aviso por e-mail. Números iniciais, todos configuráveis: cerca de 10 logins por minuto por IP, 5 cadastros por hora por IP, 5 recuperações por hora por e-mail.

Sessão do estudante: renovação por uso, teto absoluto de 30 dias. Sessão do Owner: teto de 12 horas. Mudar plano, desativar usuário e excluir conta pedem senha de novo e um MFA recente, da ordem de 15 minutos. IP não trava a sessão, porque isso quebra o uso no celular. IP e o identificador do navegador entram só na auditoria.

MFA do Owner é TOTP, com códigos de recuperação guardados como hash. SMS fica de fora. Estudante sem MFA no MVP. Passkeys podem substituir o TOTP mais adiante, na mesma porta de segundo fator.

Autorização, da borda para dentro:

- Política de fallback na API: sem autenticação, a rota não existe para o chamador. Públicas, e marcadas uma a uma: cadastro, login, Google, confirmação, recuperação e a vitrine de planos.
- `/api/admin` exige Owner. O teste de convenção falha o build se um endpoint dessa área nascer sem a política.
- O caso de uso do estudante recebe o `UserId` da sessão e consulta com ele. Não há leitura só pelo id da URL.
- O worker confirma de novo que documento, concurso e assunto pertencem ao `UserId` gravado na linha do job, antes de ler o arquivo ou chamar o LLM.
- O Vue esconde menu. Isso não é controle.

## 4. Proteção por módulo

**Identity.** Hash de senha, sessão revogável, tokens de e-mail, bloqueio, MFA do Owner, vínculo seguro do Google e a regra de que só o comando de linha cria Owner.

**Concursos.** Toda linha tem o dono. Disciplina e assunto nascem `Proposed`. Geração só aceita `Confirmed`. O estudante não escolhe o `UserId` nem confirma assunto de outro concurso.

**Documents.** Validação do PDF, chave opaca, arquivo fora do frontend, download depois da posse, job com o dono. O texto da página segue a mesma posse do arquivo.

**Flashcards.** Card e revisão herdam o dono do assunto. A citação tem de ser um trecho presente na página daquela conta. Falha na geração não confirma consumo.

**Subscription.** Única escrita de plano, preço e saldo. O estudante não tem método de alterar a própria assinatura. No MVP, quem muda plano é um caso de uso de Owner. A reserva da cota é uma atualização condicional: o banco só insere a reserva se o confirmado mais o pedido couber no limite. A chave de idempotência é única por conta e operação.

**Audit.** Append-only. O estudante não lê auditoria de plataforma. O Owner lê sem receber senha, token ou texto integral de edital.

**API.** Fallback autenticado, cabeçalhos, limite de taxa, limite de tamanho do corpo, erro genérico em publicação e OpenAPI só em desenvolvimento.

**Worker.** Processo separado, usuário sem privilégio de administrador, sem shell montado com nome de arquivo, egresso apenas para o provedor de LLM, teto de tempo, página e memória.

**Frontend.** Sem chave, sem papel autoritativo, sem HTML cru vindo do modelo ou do PDF.

## 5. Ameaças e como verificar

**SQL Injection.** Alguém coloca SQL no nome do concurso, no assunto ou num filtro, esperando que a frase entre crua na consulta. Afeta os módulos que persistem, em especial Concursos e Flashcards. A proteção é o EF Core parametrizado, na Infrastructure, e a proibição de concatenar texto de usuário em SQL. O teste de arquitetura ou a revisão recusa SQL interpolado. O teste de API grava um nome com aspas e comandos e confirma que a linha foi salva como texto.

**XSS.** O modelo, ou um edital, devolve HTML e a tela interpreta como página. O cookie HttpOnly não vai para o script; o alvo passa a ser a ação feita com a sessão. Afeta o frontend e qualquer módulo que a sessão alcance. A proteção é interpolação de texto do Vue, proibição de HTML cru para conteúdo de IA e de PDF, Content-Security-Policy restrita à própria origem, `nosniff` e PDF servido como anexo. A camada é o frontend mais os cabeçalhos na API. O teste renderiza card e assunto com marcação e confirma que o navegador mostra o texto. Um teste de cabeçalho confere a política de conteúdo.

**CSRF.** Outro site dispara uma requisição ao Editalize levando o cookie de quem está logado. Afeta todos os comandos da API. A proteção é `SameSite=Lax` mais antiforgery no header, na API. O teste envia o POST sem o header e recebe recusa; com o header emitido pela própria API, a mesma ação segue.

**IDOR.** O estudante troca o identificador na URL ou no JSON e lê o edital, o card, o desempenho ou o arquivo de outra conta, ou enfileira geração no assunto alheio. Afeta Concursos, Documents, Flashcards e Subscription. A proteção é o `UserId` da sessão dentro do caso de uso, de novo no worker, na Application. O teste sobe duas contas, cria o recurso na primeira e repete a chamada com a sessão da segunda, inclusive no endereço de download. A resposta é a mesma de “não existe”.

**Força bruta.** Tentativas seguidas de senha numa conta conhecida. Afeta Identity. A proteção é bloqueio temporário e limite de taxa, na API e no Identity. O teste dispara mais tentativas do que o limite e passa a receber bloqueio.

**Credential stuffing.** Senhas vazadas de outros sites, testadas em muitas contas, abaixo do limite de uma conta só. Afeta Identity. No MVP, o limite por IP e o bloqueio por conta reduzem o volume. Na versão pública, entra CAPTCHA depois de falhas repetidas e, se couber no prazo, consulta de senha vazada pelo prefixo do hash, sem enviar a senha inteira a terceiros. O teste confirma o limite por IP mesmo quando cada tentativa usa um e-mail diferente.

**Session hijacking.** Alguém copia o cookie por canal inseguro, por XSS ou por log. Afeta Identity e, a partir daí, todos os módulos. A proteção é HTTPS obrigatório, HSTS na publicação, cookie `__Host-` `HttpOnly` `Secure`, sessão só pelo hash, renovação do identificador no login e revogação ao mudar a senha. Camadas: borda HTTPS, API e Identity. O teste confere os atributos do cookie, recusa sessão revogada e recusa a API em HTTP na configuração de publicação.

**Manipulação da requisição.** O cliente envia papel, preço, saldo, `EmailConfirmed` ou o `UserId` de outra pessoa junto de um JSON válido. Afeta Identity, Subscription e qualquer comando que grave entidade. A proteção é DTO explícito, na API e na Application. O teste manda esses campos a mais e verifica que papel, plano e dono permanecem os que o servidor decidiu.

**Abuso de API.** Rajada de cadastro, de upload ou de geração para queimar crédito ou ocupar o worker. Afeta Documents, Flashcards e Subscription. A proteção é cota, um job em andamento por conta, limite de taxa e tamanho de página. Camadas: API, Subscription e Worker. O teste dispara gerações paralelas acima do limite e confirma que o excedente não chama o provedor e não deixa saldo negativo.

**Mass assignment.** O mesmo risco da manipulação de campos, quando o corpo da requisição vira a entidade inteira. A proteção e o teste são os do item anterior. Bind direto de entidade é defeito de revisão.

**Preço, plano e limite.** O estudante chama um endereço de upgrade, manda preço zero ou várias gerações no mesmo instante. Afeta Subscription. No MVP não existe upgrade pelo estudante. A reserva condicional e a idempotência ficam na Infrastructure do Subscription, dentro de uma transação. O teste de integração com duas transações concorrentes no último crédito deixa uma seguir e a outra receber a recusa de cota. Repetir a mesma chave devolve o mesmo resultado e não debita de novo.

**Negação de serviço.** PDF enorme, corpo JSON gigante, lista sem paginação ou milhares de logins. Afeta API, Documents e Worker. A proteção é teto de corpo, teto de arquivo, paginação com tamanho máximo, timeout e limite de páginas no parser, na API e no Worker. O teste envia arquivo e JSON acima do teto e recebe recusa antes do parser e antes do LLM.

**Exposição de informação.** Erro de banco, stack, string de conexão, prompt ou token de e-mail chegam ao cliente ou ao log. Afeta a API e o Audit. Em publicação, o erro é genérico; log de dados sensíveis do EF fica desligado; health check não mostra conexão. O teste percorre login inválido, recurso alheio e exceção provocada e confere que a resposta não contém esses conteúdos.

## 6. Arquivos e inteligência artificial

O upload só aceita PDF. A extensão não decide: os primeiros bytes têm de ser de PDF, o tipo anunciado é ignorado se discordar, e o tamanho máximo vem da configuração do servidor. Um ponto de partida é 20 MB, ajustável. Há também teto de páginas. O nome original fica só como rótulo de exibição. O caminho em disco é uma chave gerada. Se a implementação for em disco local, o caminho final tem de continuar dentro do diretório previsto. O arquivo mora fora da pasta pública do Vue e só sai por um endpoint da API, como anexo, depois da checagem de dono.

Exclusão de concurso ou de conta apaga o arquivo no mesmo fluxo. Falha no meio deixa uma varredura posterior de órfãos, na versão pública. Enquanto isso, a chave não é adivinhável e não há listagem pública.

Antivírus de assinatura não entra no MVP. O PDF não é executado e não é aberto dentro da página. Um scanner de malware conhecido não impede defeito de parser, que é o risco real. O que reduz esse risco é o processo separado, o usuário sem privilégio, a ausência de shell com entrada do arquivo, e os tetos de tempo, memória e páginas. Na primeira versão pública, o worker passa a rodar em contêiner com sistema de arquivos raiz somente leitura e saída de rede limitada ao provedor de LLM. Antivírus volta a ser avaliado se o produto aceitar outros tipos de arquivo.

Durante o processamento, o worker relê a posse. Página sem texto vai para OCR e, se continuar ilegível, o job falha. Essa falha não vira disciplina vazia nem “assunto que não cai”.

A integração com IA fica atrás da porta já definida na arquitetura. O adaptador é o único código com a chave e o único que abre conexão com o provedor. Ele não referencia Identity nem Subscription e não tem método de mudar papel, preço ou plano. O caso de uso reserva a cota, chama a porta e confirma ou libera.

O pedido ao modelo leva um enunciado fixo, gravado no servidor, e o texto do documento num bloco de dado. O estudante não envia prompt. Ele escolhe um assunto confirmado. O adaptador manda só as páginas daquele assunto e daquela conta. Não há ferramentas, função nem acesso a banco para o modelo. A resposta tem de ser JSON no formato esperado; campo extra é descartado. Cada citação é conferida por código, como substring da página, antes de existir disciplina ou card. Card sem citação não é salvo. Se nenhum card sobreviver, o job falha e a reserva cai.

Segredo não entra no enunciado. Se o modelo repetir o enunciado, isso não volta para o Vue. Erro do provedor também não volta cru. O log guarda identificadores do job, da conta e do documento, o resultado da verificação e o custo em tokens quando o provedor informar. Não guarda o PDF, o prompt completo nem a chave.

Consumo: teto de tokens configurado no servidor, timeout, uma geração em andamento por conta e a cota do plano. A chave de idempotência impede que um duplo clique vire duas chamadas ao provedor.

Antes de um edital real de usuário sair para um modelo externo, o contrato ou a configuração desse provedor precisa dizer o que ele retém.

## 7. Modelo SaaS

O SQL Server é a fonte de plano, preço e saldo. A vitrine lê o catálogo público. O botão de assinar, no MVP, não muda direito nenhum: a assinatura paga só muda quando o Owner executa o caso de uso administrativo. O corpo dessa ação não aceita preço. O preço continua o da linha do plano.

A reserva condicional impede saldo negativo e impede que requisições simultâneas ultrapassem o limite. Trabalho que falha libera a reserva na mesma transação em que o resultado deixaria de ser gravado. A API recusa a operação mesmo que a tela ainda mostre saldo.

Cupom não existe no MVP. Quando existir, o desconto será calculado em Subscription, com uma linha única de resgate por conta e cupom. O cliente não envia o valor com desconto.

Gateway, no futuro, entra pela porta já prevista. A URL de retorno do checkout só exibe que a confirmação está pendente. O direito muda quando o webhook chega com assinatura válida, horário dentro da tolerância, valor igual ao do plano e uma chave que não foi processada antes. Esse conjunto passa a ser obrigatório no dia em que a cobrança for ligada. Até lá, não há endpoint que simule pagamento aprovado.

## 8. Segredos e dados

Em desenvolvimento, segredo fica no user-secrets do .NET, fora do repositório. Em publicação, fica em variável de ambiente injetada pelo ambiente, ou no cofre que a própria hospedagem já oferecer. Não há cofre dedicado só para o MVP.

Não vão para o Git: connection string, chave de LLM, segredo OAuth, senha do Owner, chave de proteção de dados do ASP.NET e, no futuro, segredo de webhook. `appsettings.json` leva só o que pode ser público: limites, nome de política, prazo de token. O `.gitignore` cobre user-secrets, `.env` e arquivo de desenvolvimento que tenha senha. Quando o repositório remoto existir, a varredura de segredo do próprio Git entra no pipeline. Isso é da primeira versão pública.

A chave do Data Protection, que protege cookie e token, fica em diretório persistente fora do código, com backup restrito. Sem isso, um restart invalida sessão e token de e-mail, e duas instâncias não concordam. Rotação guarda a chave anterior até as sessões velhas vencerem.

O SQL Server tem dois logins. O da aplicação lê e escreve os schemas do produto e não altera estrutura. O de migration só roda no deploy. No SSMS, a conta administradora da máquina não é a conta da API. Conexão por TLS, instância sem porta pública, log sensível do EF desligado em publicação. No desenvolvimento local, a connection string fica em user-secrets ou variável de ambiente; `TrustServerCertificate` só vale nessa máquina. Backup do SQL Server, cifrado, com acesso equivalente ao de Owner, prazo de retenção definido e um restore ensaiado antes da versão pública. Em publicação, o repouso usa TDE ou a criptografia do disco da instância. Backup não se apaga no segundo em que o titular pede exclusão; ele expira pela retenção. Isso precisa estar dito na política, com revisão jurídica.

Criptografia em trânsito: HTTPS e HSTS na publicação, TLS até o banco, o LLM e o SMTP. Em repouso, a criptografia é a do disco ou do serviço gerenciado. Criptografar o PDF de novo dentro da aplicação não muda a fronteira, porque o worker precisa do texto claro para ler e citar. O controle do arquivo é posse, diretório fechado e backup cifrado.

Coleta mínima do MVP: e-mail, nome de exibição, hash de senha, sessões e o material de estudo que a própria pessoa enviou. Sem CPF, telefone ou endereço até existir uma razão de produto.

Retenção técnica inicial, sujeita ao jurídico: sessão e token expiram e são apagados; log de segurança sem conteúdo de documento, por um prazo curto e fixo; material de estudo, pela vida da conta; auditoria de exclusão, sem dado pessoal, pelo prazo em que a plataforma precisar provar que atendeu o pedido.

## 9. LGPD: técnico e jurídico

Dá para construir no software:

- Inventário dos dados do MVP e a finalidade de prestar o estudo desta conta.
- Exportação da conta, em JSON mais os PDFs dela.
- Exclusão que apaga arquivo, concurso, card, sessão e usuário, e anonimiza o que precisar sobrar.
- Cookie de sessão estritamente necessário, sem cookie de analytics no MVP. Se um cookie não essencial entrar depois, ele só nasce depois do consentimento.
- Trilha de acesso administrativo a dado de estudante.
- Lista técnica de subprocessadores: hospedagem, e-mail, Google, provedor de LLM e armazenamento.
- Apagar sessão vencida e token usado.

Precisa de revisão jurídica:

- Base legal do tratamento e o texto da política de privacidade e dos termos.
- Se o edital, que pode nomear terceiros, exige algum dever extra.
- Transferência internacional quando o LLM estiver fora do Brasil, e o contrato de retenção.
- Prazo legal de guarda de pagamento, quando a cobrança existir.
- Se a plataforma precisa de encarregado formal.
- Idade mínima e o que fazer se um menor criar conta.
- Procedimento de incidente e comunicação à autoridade e aos titulares.

## 10. Auditoria e monitoramento

Entram na trilha: login bem-sucedido e falho, bloqueio, criação e revogação de sessão, confirmação de e-mail, acesso à área administrativa, mudança de plano, exclusão de conta, recusa de posse em recurso alheio, falha repetida de job e, no futuro, webhook de pagamento. Ficam de fora senha, hash, cookie, token, chave, prompt, corpo de PDF e stack com connection string.

Cada registro tem ator, ação, tipo, identificador, data e um metadado curto. O estudante não apaga essa trilha. Ela não substitui o log operacional do Serilog, que leva o id de correlação do job.

Antes de disponibilizar o MVP, a trilha e o log estruturado bastam para investigar um incidente à mão. Na primeira versão pública, o Owner recebe alerta em casos poucos e graves: login administrativo, pico de falha de login, job que esgotou as tentativas e falha de backup.

## 11. Testes

Os testes de segurança usam duas contas reais em `EditalizeTests`, outro banco da mesma instância local:

- Autenticação: senha errada, conta bloqueada, e-mail não confirmado, token de reset usado duas vezes, Google que tentaria vincular e-mail não confirmado, cookie sem os atributos exigidos.
- Autorização: estudante na rota administrativa, anônimo em rota de estudo, fallback quando alguém esquece a política.
- Isolamento: o par de contas em concurso, disciplina, assunto, download, card, revisão, desempenho e job.
- Manipulação: campos de papel, preço, saldo e `UserId` no JSON.
- Upload: extensão mentida, bytes que não são PDF, arquivo acima do teto, nome com caminho.
- Cota: limite exato, concorrência no último crédito, repetição da mesma chave, falha de geração que não confirma consumo.
- IA, sem provedor real: resposta com citação inexistente é descartada; resposta que pede mudança de plano não altera Subscription. O teste de arquitetura impede o adaptador de referenciar os módulos de conta e de plano.
- Dependências: `dotnet` e npm acusam pacote vulnerável no restore.
- Processo: OpenAPI desligado fora do desenvolvimento, segredo fora do Git, revisão de qualquer SQL manual e de qualquer HTML cru.

## 12. Checklist

**Obrigatório antes de disponibilizar o MVP**

- Cookie `__Host-` `HttpOnly` `Secure` `SameSite=Lax`, sessão só por hash, sessão nova no login, revogação ao trocar senha.
- Fallback autenticado, `/api/admin` só com Owner, nenhum endpoint de promoção, Owner criado só pelo comando de linha.
- MFA TOTP no Owner e reautenticação para mudar plano, desativar usuário e excluir conta.
- Mensagem genérica em login, cadastro e recuperação; hash de senha; bloqueio temporário e limite de taxa.
- DTO explícito, sem bind de entidade.
- `UserId` da sessão em todo caso de uso de estudante e nova conferência no worker.
- PDF por bytes reais, tamanho e páginas limitados, chave opaca, fora da pasta pública, download como anexo depois da posse.
- Worker sem privilégio de administrador, sem shell com nome de arquivo, com timeout.
- Reserva atômica de cota, idempotência e liberação se a geração falhar.
- Citação conferida por código, sem ferramenta de negócio para o modelo, chave de LLM só no adaptador.
- HTTPS, TLS até o banco, segredos fora do Git, dois logins no SQL Server, erro genérico em publicação.
- Exportação e exclusão da conta, trilha de auditoria sem segredo, testes de isolamento e de cota no conjunto automatizado.

**Importante para a primeira versão pública**

- HSTS, CAPTCHA após falhas de login, alerta de login administrativo, de pico de falha e de backup.
- Contêiner do worker com rede de saída restrita.
- Restore de backup ensaiado e varredura de arquivo órfão.
- Varredura de segredo no repositório remoto.
- Política de privacidade e termos revisados por jurídico, inclusive a retenção do provedor de LLM, antes de edital real de cliente ser enviado.
- Consulta de senha já vazada, se o prazo permitir.

**Evolução futura**

- Passkeys, MFA opcional do estudante, antivírus se surgirem outros tipos de arquivo, criptografia de aplicação no PDF, SIEM.
- Cupom com resgate único.
- Webhook de pagamento com assinatura, valor conferido e idempotência, obrigatório somente quando a cobrança existir.
- Rate limit no SQL Server se houver mais de uma instância da API. Redis continua condicionado ao gargalo descrito na arquitetura.
