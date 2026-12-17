# Administração

Papéis, MFA do proprietário, plano gratuito e o painel inicial. Concursos, editais, provas, flashcards, pagamentos e exclusão de conta ficam para as próximas etapas.

## Papéis e políticas

O cadastro público e o Google criam somente `Student`. O papel `Owner` não entra no corpo da requisição. Não há endpoint para trocar o próprio papel.

| Política | Exigência |
|---|---|
| `OwnerSetup` | Papel `Owner`. Serve só para configurar o MFA |
| `Owner` | Papel `Owner` e o claim `amr=mfa` |

`/api/admin` usa a política `Owner`. Uma sessão que só validou a senha não abre o painel. O guard do Vue consulta `GET /api/auth/me`; a autorização continua no servidor.

## Primeiro proprietário

Não existe promoção pública. Na raiz do repositório, com os três valores no user-secrets ou em variável de ambiente:

```powershell
dotnet user-secrets set "Owner:Email" "email-do-proprietario" --project src/Editalize.Api
dotnet user-secrets set "Owner:Password" "senha-que-atende-a-politica" --project src/Editalize.Api
dotnet user-secrets set "Owner:Name" "Nome" --project src/Editalize.Api
dotnet run --project src/Editalize.Api -- owner-init
```

O comando cria o papel, a conta confirmada e o plano gratuito. Se já existir um proprietário, ele recusa e não substitui a conta. A senha não fica no código, na migration nem no Git. Os campos de `appsettings.json` estão vazios.

## MFA

O estudante não precisa de MFA. O proprietário configura um aplicativo TOTP em `/admin/seguranca`: a API devolve a chave e o endereço `otpauth`, e o navegador desenha o QR Code. O código confirma a ativação e a API devolve os códigos de recuperação uma vez. No login seguinte, a senha abre só o desafio de cinco minutos; o painel espera o TOTP ou um código de recuperação. O código de recuperação é invalidado pelo Identity depois do uso.

Desativar o MFA ou gerar novos códigos de recuperação pede uma verificação nova: senha e código atual para desativar, código atual para regenerar. Segredo e código não entram no log nem na auditoria.

## Plano gratuito

Todo cadastro, por senha ou por Google, recebe o plano `free` na mesma transação da conta. A confirmação de e-mail sai depois do commit. Repetir a associação não cria outra linha. O corpo da requisição não escolhe plano. Os limites de flashcards, editais, provas e IA existem como colunas nulas. Nenhum número foi definido nesta etapa.

## Contas e auditoria

O proprietário lista, pesquisa e pagina usuários, vê nome, e-mail, cadastro, confirmação, papel, plano e estado. Suspender grava `SuspendedAt`, revoga as sessões e troca o carimbo de segurança. A conta suspensa recebe a mesma recusa genérica do login. Reativar devolve o acesso normal. O último proprietário ativo não pode ser suspenso por essa operação. Não há exclusão definitiva.

A trilha fica no schema `audit`, com autor, ação, recurso, resultado e horário. Não guarda senha, token, cookie, código de recuperação nem segredo.

## Migrations

Além de `InitialIdentity`, esta etapa adiciona `AccountStatus` no schema `identity`, `FreePlan` no schema `subscription` e `AuditTrail` no schema `audit`. Aplique as três quando o login do SQL Server existir:

```powershell
dotnet tool restore
dotnet ef database update --project src/Modules/Identity --startup-project src/Editalize.Api
dotnet ef database update --project src/Modules/Subscription --startup-project src/Editalize.Api
dotnet ef database update --project src/Modules/Audit --startup-project src/Editalize.Api
```
