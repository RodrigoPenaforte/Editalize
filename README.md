# Editalize

Monólito modular com autenticação, papéis, MFA do proprietário, plano gratuito e o painel administrativo inicial. A visão do produto, a arquitetura e a segurança estão em `docs/`.

O backend usa a LTS do .NET 10. O SDK instalado pode ser o 11, que compila o `net10.0`. O banco é Microsoft SQL Server, com Entity Framework Core e o provedor `Microsoft.EntityFrameworkCore.SqlServer`.

## Projetos

A solução não usa um único projeto `Domain` / `Application` / `Infrastructure`. Cada módulo é um projeto, com essas pastas dentro dele. Foi a organização aprovada para os contextos não se misturarem.

| Projeto | Função |
|---|---|
| `Editalize.Api` | HTTP, composição, erro padronizado, health check e OpenAPI em desenvolvimento |
| `Editalize.Worker` | Processo em segundo plano, ainda sem job de negócio |
| `Editalize.Shared.Kernel` | Nome da connection string e tipos técnicos mínimos |
| `Editalize.Modules.Identity` | Conta e acesso. Perfil do usuário entra aqui |
| `Editalize.Modules.Concursos` | Concurso, edital, disciplina e assunto |
| `Editalize.Modules.Documents` | Arquivo e extração |
| `Editalize.Modules.Flashcards` | Cards, revisão e desempenho |
| `Editalize.Modules.Subscription` | Plano, assinatura e cota |
| `Editalize.Modules.Audit` | Trilha |
| `frontend` | Vue 3, TypeScript, Vite, Vuetify, Vue Router e Pinia |

Cadastro, login, sessão, confirmação de e-mail, recuperação de senha e Google estão em `docs/autenticacao.md`. Papéis, MFA, plano gratuito e o painel estão em `docs/administracao.md`. Ficam de fora, de propósito: análise de questões, pagamentos e adaptador de IA.

## Banco local

A instância é a do SQL Server já instalada na máquina, administrada pelo SSMS. Não há banco em Docker.

Em desenvolvimento, a API e o worker leem:

`Server=localhost;Database=EditalizeDb;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=False`

Esse texto não tem senha e está em `appsettings.Development.json`. Se a instância for `localhost\SQLEXPRESS`, ou se o acesso for por login SQL, a connection string real vai para o user-secrets, não para o Git.

```powershell
dotnet user-secrets set "ConnectionStrings:EditalizeDb" "Server=localhost;Database=EditalizeDb;User Id=editalize_dev;Password=troque-esta-senha;TrustServerCertificate=True" --project src/Editalize.Api
dotnet user-secrets set "ConnectionStrings:EditalizeDb" "Server=localhost;Database=EditalizeDb;User Id=editalize_dev;Password=troque-esta-senha;TrustServerCertificate=True" --project src/Editalize.Worker
```

O user-secrets fica fora do repositório. O primeiro proprietário também sai de user-secrets, pelo comando `dotnet run --project src/Editalize.Api -- owner-init`. Outros exemplos estão em `.env.example`.

No SSMS, a conta do Windows precisa conseguir entrar na instância. Nesta máquina o login `DESKTOP-HTTV9P9\Pc Estudante` já existe e é `db_owner` apenas de `EditalizeDb` e `EditalizeTests`. Os testes de integração usam `EditalizeTests`. A migration do Identity já existe e aplica o schema `identity`:

```powershell
dotnet tool restore
dotnet ef database update --project src/Modules/Identity --startup-project src/Editalize.Api
dotnet ef database update --project src/Modules/Subscription --startup-project src/Editalize.Api
dotnet ef database update --project src/Modules/Audit --startup-project src/Editalize.Api
```

Publicação usa `Encrypt=True` com certificado válido. `TrustServerCertificate` fica na máquina local.

## Executar

Na raiz do repositório:

```powershell
dotnet test Editalize.slnx
dotnet run --project src/Editalize.Api --launch-profile http
```

A API sobe em `http://localhost:5080`.

- `GET /health/live` responde sem abrir o banco.
- `GET /health/ready` testa a connection string. Sem o SQL Server no ar, essa rota fica degradada e a API continua no ar.
- `GET /openapi/v1.json` só existe em Development.

O worker, em outro terminal:

```powershell
dotnet run --project src/Editalize.Worker
```

Ele registra os módulos e espera. Ainda não processa PDF nem geração.

Frontend:

```powershell
cd frontend
npm install
npm run dev
```

O Vite fica em `http://localhost:5173` e encaminha `/health` e `/api` para a API, mantendo o host `localhost:5173`. Cadastro, entrada, recuperação e confirmação ficam nesse endereço. O Google, quando houver Client ID e Client Secret no user-secrets, usa o redirect `http://localhost:5173/api/auth/google/callback`. Sem essas credenciais, o botão avisa que o provedor não está configurado.

## Testes

- `tests/Editalize.Architecture.Tests`: domínio e aplicação não referenciam o EF Core; um módulo não referencia outro.
- `tests/Editalize.Api.Tests`: a API sobe, `/health/live` responde, o erro genérico não devolve senha nem detalhe da exceção, e a autenticação cobre cadastro, sessão, e-mail, Google sem credencial e CSRF.
- `tests/Editalize.Modules.Tests`: nome da connection string, schema de cada módulo, política de conta externa e limite de recuperação.

Os testes que gravam conta usam `EditalizeTests`. Nenhum teste grava em `EditalizeDb`.

## O que ainda não existe

Permissões administrativas, MFA do proprietário, upload, flashcards, IA, pagamento, assinatura e telas completas de estudo. O e-mail local usa o Mailpit; a produção usa a Brevo, com a chave fora do Git. O detalhe está em `docs/autenticacao.md`. HTTPS obrigatório continua valendo antes de qualquer publicação; o perfil local `http` existe para desenvolver sem certificado.
