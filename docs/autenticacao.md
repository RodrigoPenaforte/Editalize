# Autenticação

Cadastro, sessão, confirmação de e-mail, recuperação de senha e login com Google. Papéis, MFA do proprietário, plano gratuito e o painel estão em [administracao.md](administracao.md).

## O que a API expõe

| Método | Caminho | Função |
|---|---|---|
| GET | `/api/auth/antiforgery` | Grava o cookie HttpOnly do antiforgery e o cookie legível `Editalize.Csrf` |
| POST | `/api/auth/register` | Cria estudante. E-mail já usado recebe a mesma resposta de sucesso |
| POST | `/api/auth/login` | Entra com e-mail e senha. O proprietário com MFA recebe o desafio, sem sessão do painel |
| POST | `/api/auth/logout` | Revoga a sessão e apaga o cookie |
| GET | `/api/auth/me` | Devolve a conta da sessão atual |
| POST | `/api/auth/confirm-email` | Confirma o e-mail com o token do Identity |
| POST | `/api/auth/resend-confirmation` | Reenvia a confirmação, com a mesma resposta se o e-mail não existir |
| POST | `/api/auth/forgot-password` | Envia a recuperação, com a mesma resposta se o e-mail não existir |
| POST | `/api/auth/reset-password` | Troca a senha e revoga as sessões |
| GET | `/api/auth/google` | Começa o login no Google |
| POST | `/api/auth/google/vincular` | Associa o Google à sessão já autenticada |

O retorno do Google chega em `/api/auth/google/callback`. Esse caminho é do middleware OAuth. A resposta da API não devolve token, senha nem segredo. O corpo de erro também não diz se o e-mail existe.

Os POST que mudam estado exigem o cabeçalho `X-XSRF-TOKEN`. Login, cadastro e recuperação também têm limite por IP. A recuperação ainda conta por e-mail, antes de procurar a conta, para um 429 não revelar se ela existe.

## Cookies, CORS e frontend

Em desenvolvimento o cookie de sessão se chama `Editalize.Session`. Ele é `HttpOnly` e `SameSite=Lax`. `Secure` e o prefixo `__Host-` entram só em produção, com HTTPS. A sessão desliza por até 30 dias; o registro no banco recusa a sessão depois desse prazo, mesmo que o cookie seja renovado. Troca de senha revoga todas as sessões da conta.

O navegador fala com `http://localhost:5173`. O Vite encaminha `/api` e `/health` para `http://localhost:5080` sem trocar o cabeçalho `Host`, para o cookie e o retorno do Google continuarem em `localhost:5173`. O CORS permite só essa origem e envia credenciais. Não há `Access-Control-Allow-Origin: *`.

O Vue guarda a sessão no Pinia e a recarrega com `GET /api/auth/me`. Senha e token não vão para `localStorage` nem `sessionStorage`. O guard das rotas `/app` e `/admin` só evita uma tela vazia. A API continua sendo quem autoriza.

## SQL Server

O Identity persiste no schema `identity`: usuários, papéis, logins externos, tokens e a tabela `UserSessions`, com o hash SHA-256 da sessão em `binary(32)`. As migrations são `InitialIdentity`, `AccountStatus` e `UniqueNormalizedEmail`. Plano e auditoria têm migrations próprias, descritas em [administracao.md](administracao.md).

Na raiz do repositório, com o SDK e a ferramenta local:

```powershell
dotnet tool restore
dotnet ef database update --project src/Modules/Identity --startup-project src/Editalize.Api
```

Isso cria o banco `EditalizeDb` se a conta tiver permissão, e aplica só o que falta. Não apaga dados.

Nesta máquina o serviço `MSSQLSERVER` está no ar. O erro `18456` acontecia porque o login do Windows `DESKTOP-HTTV9P9\Pc Estudante` não existia. Esse login já foi criado e mapeado como `db_owner` apenas em `EditalizeDb` e `EditalizeTests`. Ele não é `sysadmin`. Os dois bancos existem e usam `READ_COMMITTED_SNAPSHOT`. A aplicação continua com autenticação do Windows. Se a instância não for a padrão, guarde a connection string no user-secrets, como no README. Os testes de integração usam `EditalizeTests`, nunca `EditalizeDb`.

## E-mail

`IEmailSender` continua sendo a porta. O provedor sai de `Email:Provider`, sem mudar o cadastro, o login ou a recuperação.

Em desenvolvimento o valor é `Mailpit`. O SMTP local é `localhost:1025` e a caixa abre em `http://localhost:8025`. O Mailpit só guarda a mensagem nesta máquina. Nada segue para um destinatário real. O remetente local é `editalize@localhost`.

Para subir o Mailpit no Windows, baixe o executável em [github.com/axllent/mailpit/releases](https://github.com/axllent/mailpit/releases) e rode `mailpit`. As portas padrão já são as do `appsettings.Development.json`.

Em produção o valor é `Brevo`. A API usada é `POST https://api.brevo.com/v3/smtp/email`. A chave e o remetente verificado ficam no user-secrets ou em variável de ambiente, nunca no Git:

```powershell
dotnet user-secrets set "Email:Brevo:ApiKey" "cole-a-chave" --project src/Editalize.Api
dotnet user-secrets set "Email:FromAddress" "remetente-verificado-na-brevo" --project src/Editalize.Api
```

A confirmação de e-mail e a redefinição de senha usam os textos em `Infrastructure/Email/Templates`. Se o Mailpit ou a Brevo recusarem o envio, a API responde que não foi possível enviar e não diz que a mensagem saiu. O log guarda o assunto, o tipo da falha e, na Brevo, o status HTTP. Não guarda o link, o token nem a chave.

Os testes usam o provedor `Capture`, que grava o arquivo numa pasta temporária. Eles não falam com o Mailpit nem com a Brevo.

## E-mail único e provedores descartáveis

O cadastro corta espaços nas pontas e o Identity grava o e-mail normalizado em maiúsculas. `RequireUniqueEmail` continua ligado. O índice `EmailIndex`, em `identity.AspNetUsers`, é único sobre `NormalizedEmail` enquanto o valor não for nulo. Duas contas não ficam com o mesmo endereço, nem quando os cadastros chegam juntos, nem quando a única diferença é maiúscula ou minúscula. Um alias com `+` é outro endereço: `pessoa+editalize@gmail.com` não é tratado como `pessoa@gmail.com`.

Conta ativa, pendente de confirmação ou suspensa continua dona do endereço. Um segundo cadastro não cria outra linha e a API responde que o e-mail já está cadastrado. Se o aviso por e-mail ao dono da conta falhar, a resposta na tela continua a mesma. O reenvio da confirmação está em `POST /api/auth/resend-confirmation`, com o limite já existente por e-mail. A resposta do reenvio é a mesma se a conta não existir.

A exclusão definitiva ainda não existe. Quando existir, ela não apaga a linha para liberar o e-mail. Ela anonimiza gravando `Email` e `NormalizedEmail` nulos e trocando o `UserName`. O `UserManager` não aceita esse esvaziamento enquanto `RequireUniqueEmail` estiver ligado, então a anonimização grava as colunas direto. O filtro do índice solta o endereço e a linha permanece.

A lista de provedores temporários fica em `src/Modules/Identity/Infrastructure/Email/disposable-domains.txt`, um domínio por linha. Comentário começa com `#`. Para incluir um provedor, acrescente o domínio e publique de novo. Um subdomínio herda o domínio listado. Não coloque Gmail, Outlook, iCloud, Yahoo, Proton, UOL nem serviço de alias.

Dá para somar domínios sem editar o arquivo embutido:

```powershell
dotnet user-secrets set "Email:DisposableDomainsFile" "C:\dados\editalize\dominios-descartaveis.txt" --project src/Editalize.Api
dotnet user-secrets set "Email:AdditionalDisposableDomains:0" "outro.exemplo" --project src/Editalize.Api
```

A API lê o arquivo extra na subida. Se o caminho estiver errado, a lista embutida continua valendo. Reinicie a API depois de mudar o arquivo ou a configuração.

`Email:AllowTestAddresses` só vale fora de produção. Em desenvolvimento ele fica `true` para `@editalize.test`, `.test`, `.example`, `.invalid`, `.localhost`, `example.com`, `example.org`, `example.net` e `localhost` receberem mensagem no Mailpit. Em produção o código ignora essa chave, mesmo que alguém a grave como `true`. Provedor descartável é recusado em todos os ambientes. A mensagem diz para usar um e-mail permanente e não cita a lista.

Em produção a sessão não nasce enquanto o e-mail não for confirmado. Desenvolvimento e o host de teste ainda abrem a sessão, para o Mailpit e os testes de confirmação continuarem utilizáveis. O login recusado em produção usa a mesma frase de um login inválido.

## Google

Não há Client ID nem Client Secret no repositório. Os campos em `appsettings.json` estão vazios. Sem os dois, “Continuar com Google” volta para `/entrar?erro=google-indisponivel`.

No user-secrets da API:

```powershell
dotnet user-secrets set "Authentication:Google:ClientId" "cole-o-client-id" --project src/Editalize.Api
dotnet user-secrets set "Authentication:Google:ClientSecret" "cole-o-client-secret" --project src/Editalize.Api
```

No Google Cloud, o redirect URI local é `http://localhost:5173/api/auth/google/callback`. Em produção, o mesmo caminho no domínio HTTPS do site. O segredo não chega ao Vue.

Uma conta local com o mesmo e-mail não é ligada sozinha. A pessoa entra com a senha e usa “Associar Google” na área do estudante. Cancelamento e falha voltam para `/entrar` com um código fixo: `cancelado`, `falha` ou `conta-existente`.

## Testar no navegador

Dois terminais, na raiz e em `frontend`:

```powershell
dotnet run --project src/Editalize.Api --launch-profile http
npm run dev
```

Com o Mailpit em execução, abra `http://localhost:5173/cadastrar`. O nome, o e-mail e a senha (8 caracteres, maiúscula, minúscula, número e símbolo) criam um estudante. A confirmação aparece em `http://localhost:8025`. Abra o link, que aponta para `/confirmar-email`. A tela envia o código e tira ele do endereço.

Em `/entrar`, use o mesmo e-mail e a senha. A área `/app` mostra o nome. “Sair” encerra a sessão. “Esqueci a senha” manda outra mensagem para o Mailpit; `/redefinir-senha` troca a senha e derruba as sessões antigas.

Um segundo cadastro com o mesmo e-mail responde como o primeiro. A senha original continua valendo. Senha fraca recebe erro de validação. Login errado usa sempre a frase “Não foi possível entrar. Verifique os dados ou tente mais tarde.”

## Testes automatizados

```powershell
dotnet test Editalize.slnx
```

Política de conta externa, limite de recuperação, destino de redirecionamento, cookie antiforgery, login Google sem credencial e sessão anônima rodam sem banco. Cadastro, login, logout, confirmação, recuperação e a recusa de juntar contas pelo e-mail usam `EditalizeTests`. Se o SQL Server recusar o login, esses casos são ignorados até o acesso existir. Nenhum teste usa credencial real do Google.
