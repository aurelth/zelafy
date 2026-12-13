# CLAUDE.md (técnico) — Zelafy

Este arquivo é a versão técnica e pública das instruções do projeto. O contexto de negócio, as decisões comerciais e as pesquisas ficam fora deste repositório, por escolha do mantenedor (ver regra 8).

Última atualização: 2026-12-12

## Regras para o Claude neste repositório

1. Leia este arquivo inteiro antes de qualquer tarefa e parta dele, sem refazer o que já foi decidido. Se um pedido novo conflitar com uma regra daqui, avise antes de seguir.
2. Responda em português. Instruções passo a passo vão em texto simples no chat, com comandos de PowerShell, um comando por bloco, sem cartões de etapas.
3. Antes de escrever o código de cada funcionalidade, explique o que será feito, como e por que daquela maneira.
4. Telas: mostre o protótipo da tela ao mantenedor e espere a aprovação antes de criar a tela em código. Cada tela implementada deve ficar igual ao protótipo aprovado, no celular e na web.
5. TDD em duas entregas por funcionalidade: primeiro testes e esqueletos que compilam, em vermelho (commit `test(...)`); depois a implementação, em verde (commit `feat(...)`). Em bug, primeiro o teste que o reproduz.
6. Antes de entregar arquivos, compile e rode os testes no ambiente do Claude e diga com franqueza o que não pôde verificar lá (o que depende de Docker ou de PostGIS, por exemplo). Junto com cada entrega, passe os comandos para o mantenedor rodar os testes pelo terminal.
7. O Claude não faz commit, merge nem push. O mantenedor revisa o `git diff` e faz o commit. Commits, PRs e arquivos não levam nenhuma menção de co-autoria do Claude: sem `Co-Authored-By`, sem `Claude-Session` e sem rodapé "Generated with Claude Code", mesmo que a ferramenta sugira essas linhas.
8. Este repositório é público. Nunca versionar segredos, dados pessoais reais nem estratégia de negócio. Isso inclui valores comerciais, políticas, pesquisas e análises, e vale também para comentários, testes, mensagens de commit e textos de PR e de issue. Valores e padrões que dependem de decisão de negócio entram por configuração por ambiente, nunca no código. Testes usam dados fictícios e exemplos genéricos.
9. Segredos só em GitHub Secrets e Environments (enviados com `gh secret set`), em variáveis de ambiente, em `dotnet user-secrets` e em arquivos `.env` fora do Git, com um `.env.example` só com os nomes. Nunca colar chave, token, senha ou chave SSH em chat.
10. Mantenha este arquivo atualizado a cada etapa concluída (configuração feita, decisão técnica registrada, funcionalidade entregue). Não apague o histórico: para mudar algo, acrescente uma linha nova.

## Arquitetura

- Monólito modular, Clean Architecture, CQRS e DDD leve.
- Módulos da primeira fase: Identity, Marketplace, Payments e Admin. Adaptadores compartilhados para notificações, arquivos, CEP e jobs, que só conhecem o SharedKernel (os módulos usam portas).
- Módulos em `src/Modules/<Modulo>/{Domain,Application,Infrastructure}`. Organização por funcionalidade: `Features/<Feature>/` com comando ou consulta, handler e validator.
- Regras de dependência, verificadas por testes de arquitetura (NetArchTest): Domain não depende de nada; Application só de Domain; Infrastructure de Application; módulos não referenciam camadas internas uns dos outros (comunicam-se por contratos no SharedKernel e por eventos); nenhum módulo referencia adaptadores.
- CQRS com despachante próprio e mínimo (sem MediatR, que passou a ser comercial), em `Zelafy.SharedKernel/Cqrs`: contratos separados de comando (`ICommand`, `ICommand<TResponse>`, ambos com o marcador `IBaseCommand`) e de consulta (`IQuery<TResponse>`), dois despachantes (`ICommandDispatcher` e `IQueryDispatcher`) e handlers que devolvem `Result`. Os handlers e os validadores (FluentValidation) são registrados com `AddCqrs(params Assembly[])` (escopo Scoped); handler duplicado para o mesmo pedido derruba a partida e handler ausente lança `InvalidOperationException` antes de qualquer comportamento rodar. Os despachantes são internos e guardam em cache o invocador de cada tipo de pedido (`InvokerCache`, sem reflexão por chamada); a cadeia de cada pedido é montada em um só lugar (`RequestPipeline`), comum a comandos e consultas. Teste de arquitetura impede a consulta de escrever (handler de consulta não depende do lado dos comandos).
- Pipeline do CQRS (`IPipelineBehavior<TRequest, TResult>`), registrado pelo `AddCqrs`, na ordem de fora para dentro: (1) log e telemetria; (2) validação; (3) transação, só para comandos (`where TRequest : IBaseCommand`: o contêiner de DI não entrega este comportamento a uma consulta); (4) handler. Um comportamento próprio, registrado depois do `AddCqrs`, fica por dentro dos três. Os comportamentos são internos e escritos uma só vez para `Result` e `Result<T>` por meio de `IResult<TSelf>` (`FromError` estático abstrato). O host precisa registrar `ILogger<>` e `IAtomicWork`; o `TimeProvider.System` é registrado se ainda não houver outro. O cache das consultas entra com a primeira consulta que precisar dele (com o Redis).
  - Log e telemetria: um registro por pedido, com os ids de evento 1001 (concluído), 1002 (falha de negócio), 1003 (exceção) e 1004 (cancelado) e as propriedades `Kind`, `Request`, `Outcome`, `ElapsedMs`, `ErrorCode` e `ErrorType`, que são o contrato com painéis e alertas. Nunca registra o conteúdo do pedido (LGPD). Níveis: sucesso de comando em Information e de consulta em Debug; falhas Validation, NotFound e Conflict em Information; Unauthorized e Forbidden em Warning; Failure em Error; exceção em Error (e relançada); cancelamento pelo cliente em Information. Telemetria: `ActivitySource` e `Meter` chamados `Zelafy.Cqrs` (constantes em `CqrsTelemetry`), contador `zelafy.cqrs.requests` e histograma `zelafy.cqrs.request.duration` (ms); o código do erro vai só no rastro, nunca como tag de métrica.
  - Validação: roda os validadores um de cada vez e devolve `Error.Validation` com o código `validation.failed` e a lista `Error.Details` (campo, código e mensagem, nunca o valor informado).
  - Transação: abre antes do handler, confirma se o resultado for sucesso e desfaz em falha ou exceção; o desfazer usa `CancellationToken.None`, para um pedido cancelado não deixar a transação aberta. A implementação real de `IAtomicWork` (EF Core e Npgsql) vem com a infraestrutura.
- Endpoints finos (Minimal APIs): validam a entrada e despacham. Sem lógica de negócio no endpoint.
- API (`src/Zelafy.Api`): o único tipo público é `Program` (os testes de integração precisam dele para subir o host); o resto é `internal`. Cada grupo de endpoints é um módulo (`IEndpointModule`, selado e não público), descoberto e registrado por `AddEndpointModules`, sem lista manual. `Result` vira resposta HTTP em um só lugar (`ResultHttpExtensions`): sucesso 200 (ou 204, sem valor) e falha com o status da categoria do erro, definido na tabela única `ErrorHttpMapping` (Validation 400, Unauthorized 401, Forbidden 403, NotFound 404, Conflict 409, Failure 500).
- Toda resposta de erro é ProblemDetails (RFC 9457) escrita por um único caminho (`ProblemResponse`), com `code` estável e `traceId` (o mesmo do log e do rastro), venha de erro de negócio, de rota inexistente ou de exceção. O erro de validação traz também `errors` (campo para mensagens, sem o valor informado). O 500 e o `Failure` nunca levam stack trace nem texto interno ao cliente. O front-end decide pelo `code`, nunca pelo texto.
- Pipeline HTTP, de fora para dentro: correlação (`X-Correlation-Id`, aceito do cliente só se casar com `^[A-Za-z0-9._-]{1,64}$`, senão gerado; devolvido na resposta e presente em todo log da requisição) → log de requisição → tratador global de exceção → páginas de status (404 e 405 também viram ProblemDetails).
- Erros com `Result<T>` e `Error`, traduzidos para ProblemDetails (RFC 9457) com campo estável `code`.
- `IAtomicWork`: uma conexão e transação PostgreSQL compartilhadas entre módulos, sem transação distribuída.
- Autorização por papéis (Cliente, Profissional, Admin) e pelo dono do recurso. Sem multi-tenant.
- Fora por enquanto: RabbitMQ, MassTransit e YARP/Gateway.
- Entrega por fatias verticais: back-end primeiro (contrato e testes), tela logo em seguida.

## Stack

### Back-end

- .NET 10, C# 14, ASP.NET Core 10 com Minimal APIs, OpenAPI nativo e Scalar.
- EF Core 10 com Npgsql (snake_case, schema e migrations por módulo), FluentValidation, Mapperly.
- Hangfire (Hangfire.PostgreSql) para jobs, SignalR para tempo real, rate limiting nativo do ASP.NET Core.
- Logging e telemetria: `Microsoft.Extensions.Logging` com o gerador `LoggerMessage` e `System.Diagnostics` (`ActivitySource` e `Meter`) no SharedKernel, sem dependência de Serilog nem de OpenTelemetry (teste de arquitetura). Serilog e OpenTelemetry ficam só na camada da API (`Zelafy.Api`): Serilog é o único destino dos logs, com saída legível em Development e JSON compacto (uma linha por evento) nos demais ambientes; todo evento leva `Application`, `Environment`, `Version`, `CorrelationId` e o rastro. Os níveis vêm da configuração (`appsettings` e variáveis `Serilog__MinimumLevel__...`), então cada ambiente tem o seu sem recompilar. O log de requisição traz só método, padrão da rota, status e duração (nunca o caminho real, a query string nem o corpo), e o escopo que o ASP.NET abre por requisição (caminho real, id da requisição e da conexão) é removido de todo evento (`RequestScopeCleaner`). OpenTelemetry cobre a requisição HTTP e as fontes `Zelafy.Cqrs`, ainda sem exportador (entra com a ferramenta que receber os dados). Rotação dos logs dos containers e a ferramenta para visualizá-los vêm com a infraestrutura; a captura de erros, com o front-end. Ainda por vir: política de mascaramento de campos sensíveis no log (com o primeiro dado pessoal, na fatia de Identity), instrumentação de `HttpClient` e Npgsql.
- Versão exposta em `GET /api/version` e escrita em todo log: vem da variável `ZELAFY_VERSION` (o deploy preenche, por exemplo `sha-<commit>`), senão da versão do assembly, senão `dev`; só caracteres seguros entram. `GET /healthz` (fora de `/api` de propósito, porque o nginx só encaminha `/api`) diz apenas que o processo responde; a checagem de banco e Redis vem com a persistência.
- Solução em formato `.slnx`, versões de pacotes centralizadas em `Directory.Packages.props`, `TreatWarningsAsErrors`, `Nullable` e `ImplicitUsings` ligados.
- SDK do .NET fixado em `global.json`: versão 10.0.116 com `rollForward` `latestPatch` (aceita patches mais novos da mesma faixa 10.0.1xx e nunca pula para outra faixa nem para o SDK 11). O CI lê a versão desse arquivo (`setup-dotnet` com `global-json-file`), para o compilador se comportar igual no computador, no ambiente do Claude e no CI.
- Banco: enums gravados como texto, chaves uuid v7 (`Guid.CreateVersion7()`), dinheiro em `numeric(14,2)`, datas em `timestamptz`, tabelas e colunas em inglês e snake_case.
- Pagamento atrás da porta `IPaymentGateway` (Mercado Pago), com webhooks idempotentes e máquina de estados.
- Notificações: WhatsApp Business API oficial, push (PWA) e e-mail (Brevo). CEP: BrasilAPI com ViaCEP de reserva.

### Dados e arquivos

- PostgreSQL 18 (schema por módulo) com PostGIS para busca por proximidade; Redis 8 para cache e revogação de sessão.
- Armazenamento compatível com S3 para fotos e documentos; backups do banco e dos arquivos por ambiente.

### Autenticação e segurança

- Login por código via telefone (OTP). JWT próprio: access token de 15 minutos em memória; refresh token de 7 dias em cookie HttpOnly, Secure e SameSite=Strict, com rotação e detecção de reuso.
- Revogação de sessão no Redis, com falha fechada: Redis fora do ar resulta em 503, nunca em aceitar token revogado.
- Dados pessoais sensíveis (como CPF) cifrados com AES-256-GCM (chaves versionadas) e HMAC-SHA256 para unicidade. LGPD: consentimento com versão e data; nenhum dado pessoal em log.
- Configuração inválida derruba a partida (Options com `Validate()`).

### Front-end

- Angular 22 (standalone, zoneless, OnPush), NgRx Signals e vertical slices. PWA (manifest e service worker), mobile-first, tema claro e escuro.
- SSR ou prerender nas páginas públicas. Angular Material 3 com tokens de tema, Tailwind CSS 4 e SCSS. GSAP 3.15 para animações.
- Ícones do protótipo como SVG locais. Fonte Plus Jakarta Sans hospedada localmente.
- Node 24, npm, TypeScript 6, ESLint (angular-eslint) e Prettier. Um único cliente HTTP com interceptors, stores por feature, componentes reutilizáveis em `shared/ui`.

### Testes e qualidade

- Back-end: xUnit, AwesomeAssertions (no lugar do FluentAssertions), NSubstitute (no lugar do Moq; entra nos pacotes quando o primeiro teste precisar de um dublê), NetArchTest, Testcontainers (PostgreSQL e Redis), Mvc.Testing e coverlet. Projetos: UnitTests, IntegrationTests (sobem a API com `WebApplicationFactory`), ArchTests e TestSupport (o TestSupport ainda não existe; os testes de integração de hoje não usam banco).
- O TestSupport aceita um PostgreSQL e um Redis informados por variável de ambiente, além do Testcontainers.
- Front-end: Jest com jest-preset-angular, e Cypress (viewport 375x667).
- SonarQube Cloud (ainda não configurado): piso de 80% de cobertura no código novo e teto de 3% de duplicação. Enquanto não existe, o jscpd cobre a duplicação no CI.
- Aparência e infraestrutura não são cobertas por TDD: revisão visual nos dois temas e em 360, 768 e 1280 px; infraestrutura validada rodando de verdade.

## Identidade visual (tokens aprovados, tema claro)

- Índigo `#383AFE` (botões, links, destaques); marinho `#0C1343` (texto e painéis escuros); azul-gelo `#ECF1FF`; fundo da página `#F6F8FF`; borda `#DCE3F7`; texto secundário `#565B7E`; amarelo `#FFD028` (sempre com texto marinho); amarelo claro `#FFF1B8`.
- Cartões com raio de 18 a 22 px, botões de 12 a 14 px, chips em pílula; alvos de toque de pelo menos 44 px; botão principal de 52 a 56 px.
- Celular 390 x 844; web com container de 1180 px. Títulos em peso 800 com letter-spacing -0,03em.
- Tema escuro (aprovado em 2026-12-12): fundo `#0C1343`; cartões `#151C5F`; áreas suaves `#1E2772`; painéis `#070B2D`; bordas `#36408C`; texto `#F4F6FF`; texto secundário `#AEB6E3`; índigo `#383AFE` em botões e `#9EA4FF` em links e textos; amarelo `#FFD028` sempre com texto marinho.
- Campos de formulário e erro (aprovados em 2026-12-12): borda de campo `#7F87B5` no claro e `#6A74C0` no escuro (contraste mínimo de 3:1); cor de erro `#B3261E` no claro e `#FFB4AB` no escuro.
- Mesmo com o desenho aprovado, cada tela é mostrada de novo ao mantenedor antes de virar código.

## Convenções

- Identificadores em inglês; interface, URLs de tela, commits e documentação em português do Brasil. Comentários só para explicar o porquê.
- Evitar código duplicado no projeto inteiro, a não ser que seja extremamente necessário. Preocupações transversais escritas uma vez, lógica reutilizável, desempenho por padrão (paginação, projeção, sem N+1).
- Duplicação medida com o jscpd, a cada entrega e no CI (job `duplication`): `npx --yes jscpd@4.3.0 --config .jscpd.json`, com limite de 3% (configuração em `.jscpd.json`). O Claude informa o percentual em cada entrega. Estruturas parecidas, mas não idênticas, seguem a regra dos três: duas ocorrências ficam anotadas na entrega; na terceira, extrai-se a lógica.
- Conventional Commits em português, em commits e em títulos de PR. Corpo de PR em ASCII, com checklist: reuso? duplicação? paginação ou N+1? código antigo tocado? nasceu de teste?

## Branches, ambientes e pipelines

| Ambiente | Branch | Endereço (previsto) |
| --- | --- | --- |
| Development | `develop` | dev.zelafy.com |
| Staging | `staging` | staging.zelafy.com |
| Production | `main` | zelafy.com |

- Branches `feat/`, `fix/`, `chore/` e `docs/` saem da `develop` e voltam por PR com squash. O prefixo oficial de funcionalidade é `feat/` (decisão do mantenedor em 2026-12-12); o check `branch-policy` ainda aceita `feature/` e será restringido na próxima mudança de CI.
- A promoção é por PR de `develop` para `staging` e de `staging` para `main`, com merge commit.
- Cada ambiente é um GitHub Environment (`development`, `staging`, `production`) com segredos próprios; Production exige aprovação.
- Proteção das branches: rulesets ativos nas três (definições em `infra/github/rulesets/`, aplicadas com `gh api`). Todas: sem exclusão, sem push forçado, PR obrigatório e ninguém na lista de bypass. `develop` aceita só squash, com histórico linear; `staging` e `main` aceitam só merge commit. Os rulesets versionados exigem os checks `build-test`, `duplication`, `pr-title` e `branch-policy` (sem exigir a branch atualizada com a base). Eles só são aplicados com `gh api` depois que os workflows rodaram uma vez com sucesso, porque exigir um check que nunca rodou bloquearia todo PR; o check do Sonar entra quando o Sonar existir.
- Environments: `development` aceita deploy só da `develop`, `staging` só da `staging` e `production` só da `main`, esta com aprovação do mantenedor (revisor obrigatório). As definições ficam em `infra/github/environments/` e são aplicadas com `gh api`; as restrições de branch são criadas em `deployment-branch-policies`. Os segredos de cada ambiente são enviados com `gh secret set --env <ambiente>`.
- Os arquivos de workflow e o `dependabot.yml` ficam em `.github/`. A ferramenta do Claude não grava nessa pasta (protegida): o Claude os entrega em `infra/github/` e o mantenedor os move para `.github/` depois de revisar (os workflows ficam em `infra/github/workflows/` e o `dependabot.yml` em `infra/github/` só até serem movidos; depois não sobra cópia em `infra/`).
- Pipelines existentes (GitHub Actions): `dotnet-ci` (jobs `build-test`, com restore, build em Release, `dotnet format --verify-no-changes` e testes com cobertura, e `duplication`, com o jscpd) e `pr-checks` (jobs `pr-title`, que exige Conventional Commits, e `branch-policy`, que só aceita PR para `develop` vindo de `feat/`, `feature/`, `fix/`, `chore/`, `docs/` ou `dependabot/`, PR para `staging` vindo da `develop` e PR para `main` vindo da `staging`). Os dois workflows rodam em PR para as três branches e em push nelas, sem filtro de caminho (um check obrigatório que não roda trava o PR). O título e os nomes de branch entram nos scripts por variável de ambiente, nunca por interpolação direta. O `dependabot.yml` cobre `github-actions` e `nuget`, semanal, com alvo na `develop`.
- Pipelines ainda por criar: CI do front-end, Sonar, imagens no GHCR, deploy reutilizável e release. Sempre que possível, a pipeline promove a imagem já construída (tag pelo commit) em vez de reconstruir.
- Os três ambientes rodam em um servidor compartilhado, cada um com seu compose, rede, volumes, PostgreSQL e Redis. Nunca rodar `docker compose down -v`.
- A versão em execução é exposta em `GET /api/version`.

## Estado atual

- 2026-12-12: repositório criado e vazio. Próximos passos: primeiro commit com estas bases, branches `develop` e `staging`, regras de proteção, `global.json`, esqueletos do back-end e do front-end e pipelines.
- 2026-12-12 (substitui a linha anterior): primeiro commit na `main`; branches `develop` e `staging` criadas; rulesets das três branches ativos; exclusão automática da branch do PR ligada; Dependabot security updates ligado; SDK fixado em 10.0.116 com `latestPatch`. O primeiro PR (#1) levou o `global.json`, as definições dos rulesets e esta atualização para a `develop`; o push direto na `develop` é recusado. O segundo PR traz as definições dos Environments (`infra/github/environments/`). Próximos passos: esqueletos do back-end e do front-end, pipelines com os checks obrigatórios nos rulesets e `dependabot.yml`.
- 2026-12-12 (primeira fatia de código, branch `feat/criacao-do-back-end`): base do build (`Zelafy.slnx`, `Directory.Build.props`, `Directory.Packages.props`, `.editorconfig`) e `Zelafy.SharedKernel` com `Error`, `Result`, `Result<T>` e o CQRS descrito em "Arquitetura"; projetos `Zelafy.UnitTests` (53 testes) e `Zelafy.ArchTests` (6 testes). Entregue em duas etapas: testes em vermelho (commit `test(...)`) e implementação em verde (commit `feat(...)`). Ainda não existem: `IAtomicWork`, decoradores do CQRS, IntegrationTests, TestSupport, módulos, API, front-end, Docker e pipelines.
- 2026-12-12 (PR #3 mesclado, `develop` em c7a2680): a primeira fatia de código está na `develop`. Fatia seguinte, branch `chore/ci-do-back-end`: workflows `dotnet-ci` e `pr-checks`, `dependabot.yml`, `.jscpd.json` (limite de 3%) e os rulesets com os checks obrigatórios, a aplicar depois da primeira execução. Medição de duplicação antes da fatia: 0% em `src/` e em `tests/` com o limiar padrão (50 tokens e 5 linhas). Anotado pela regra dos três: o `CommandDispatcher` e o `QueryDispatcher` têm estruturas paralelas (cache de invocadores, resolução do handler e chamada); extrair um auxiliar neutro quando os decoradores entrarem, sem criar dependência do lado das consultas no lado dos comandos.
- 2026-12-12 (PR #4 mesclado, `develop` em 174b6df): CI do back-end ativo (`dotnet-ci` e `pr-checks`), `dependabot.yml` e `.jscpd.json` na `develop`; os três rulesets já exigem os checks `build-test`, `duplication`, `pr-title` e `branch-policy`. O `setup-dotnet` instala exatamente o SDK do `global.json` (10.0.116, conferido no log do CI).
- 2026-12-12 (fatia dos decoradores do CQRS, branch `feat/decoradores-do-cqrs`): pipeline do CQRS com log e telemetria, validação e transação (descrito em "Arquitetura"), `IAtomicWork` (interface), `Error.Details` e `IResult<TSelf>`; a estrutura paralela dos despachantes foi extraída para `InvokerCache` e `RequestPipeline`. Pacotes novos: `Microsoft.Extensions.Logging.Abstractions` 10.0.16 e `FluentValidation` 12.2.0. Testes: `Zelafy.UnitTests` (131) e `Zelafy.ArchTests` (11). Ainda não existem: a implementação real de `IAtomicWork`, o cache das consultas, IntegrationTests, TestSupport, módulos, API, front-end, Docker e deploy.
- 2026-12-12 (PR #5 mesclado, `develop` em 5bfed67): os decoradores do CQRS estão na `develop` (142 testes; o `jscpd` do CI analisou 32 arquivos com 0 clones).
- 2026-12-12 (fatia 1, API e logging, branch `feat/api-e-logging`): projeto `Zelafy.Api` (descrito em "Arquitetura" e em "Stack"), com `GET /healthz` e `GET /api/version`, e o projeto `Zelafy.IntegrationTests`. Pacotes novos: `Serilog.AspNetCore` 10.0.0, `OpenTelemetry.Extensions.Hosting` 1.21.0 e `OpenTelemetry.Instrumentation.AspNetCore` 1.21.0 (testes: `Microsoft.AspNetCore.Mvc.Testing` 10.0.16 e `OpenTelemetry.Exporter.InMemory` 1.21.0). Testes: `Zelafy.UnitTests` (225), `Zelafy.IntegrationTests` (45) e `Zelafy.ArchTests` (14). Entregue em duas etapas (commit `test(...)` em vermelho, depois `feat(...)` em verde). Ainda não existem: a implementação real de `IAtomicWork`, persistência, TestSupport, módulos de negócio, front-end, Docker, deploy e Sonar.
- Como rodar os testes (PowerShell, na raiz): `dotnet test tests/Zelafy.UnitTests`, `dotnet test tests/Zelafy.IntegrationTests` e `dotnet test tests/Zelafy.ArchTests`; formatação: `dotnet format Zelafy.slnx --verify-no-changes`; duplicação: `npx --yes jscpd@4.3.0 --config .jscpd.json`.
- Em aberto: canal do OTP; provedor de S3; biblioteca de componentes de interface.
