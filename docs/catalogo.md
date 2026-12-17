# Catálogo público

O catálogo **Encontre seu Concurso** fica no módulo Concursos. Ele não cria um segundo cadastro pessoal. Os registros importados são compartilhados. O estudante adiciona um registro aos próprios concursos, e esse vínculo passa pelo limite do plano.

As fontes são públicas e gratuitas, licença Creative Commons Atribuição 4.0 Internacional (CC BY 4.0):

- Radar Concursos, arquivo histórico em CSV: https://radardeconcurso.com.br/dados/concursos.csv — página https://radardeconcurso.com.br/dados
- Vagalix, concursos com inscrições abertas em JSON: https://www.vagalix.com.br/dados/concursos-abertos.json — página https://www.vagalix.com.br/dados/

Nenhuma das duas bases representa todos os concursos do Brasil. As fontes não publicam cargo. O Editalize não inventa esse campo. Quando a Vagalix não publica o ano, o ano usado na pesquisa é o da data de inscrição ou, na falta dela, o da prova. Um estado `BR` permanece como veio da fonte e não vira região nem abrangência nacional.

A pesquisa lê o SQL Server. Ela não consulta os sites a cada busca. A importação baixa somente os endereços configurados em `Catalog`, ambos HTTPS e com o host fixo. Uma falha de download grava o erro e mantém os registros anteriores. Um registro que suma de um arquivo novo não é apagado.

Para importar manualmente, com a API parada ou em outro processo:

```powershell
dotnet run --project src/Editalize.Api -- catalog-import
```

O worker repete a importação no horário local `Catalog:SyncHourLocal` (padrão 4). Ele não resolve o serviço de concursos pessoais.

A situação mostrada ao estudante usa as datas de inscrição e a data de hoje. O texto da fonte só entra quando as datas não decidem. O edital oficial, no link publicado, prevalece sobre o resumo.
