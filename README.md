# Zelafy

Plataforma web (PWA) de serviços locais. Este repositório reúne o back-end (.NET), o front-end (Angular) e a infraestrutura de entrega.

> Estado: back-end em construção (API, persistência e login por código de celular). O front-end (`web/`) tem o esqueleto do Angular (PWA, tema claro e escuro) e as telas de entrar e de cadastro. O deploy automático de Development (workflow `Deploy Development`) está em operação em dev.zelafy.com.

## Visão técnica

- Monólito modular em .NET 10, com Clean Architecture, CQRS e DDD leve.
- Front-end em Angular 22, mobile-first e instalável (PWA).
- PostgreSQL, Redis e armazenamento compatível com S3.
- Testes de unidade, de integração e de arquitetura, com TDD desde o início.
- Detalhes de stack, arquitetura e método de trabalho: [CLAUDE.md](CLAUDE.md).

## Ambientes e branches

| Ambiente | Branch | Endereço (previsto) |
| --- | --- | --- |
| Development | `develop` | dev.zelafy.com (no ar) |
| Staging | `staging` | staging.zelafy.com |
| Production | `main` | zelafy.com |

O deploy automático de Development (imagens no GHCR, compose e `deploy.sh`) está descrito na seção "Imagens e deploy (Development)" do [CLAUDE.md](CLAUDE.md).

O trabalho nasce em branches `feat/`, `fix/`, `chore/` ou `docs/`, saídas da `develop`, e volta por pull request. A promoção segue de `develop` para `staging` e de `staging` para `main`, também por pull request.

## Desenvolvimento local

O banco de desenvolvimento sobe com `docker compose -f compose.dev.yaml up -d --wait` e a API roda com `dotnet run --project src/Zelafy.Api`. O front-end roda dentro de `web/`, com `npm ci` e `npm start`. O passo a passo completo, com a senha e as chaves locais, está na seção "Desenvolvimento local" do [CLAUDE.md](CLAUDE.md).

## Segurança

- Segredos nunca entram no repositório: ficam em variáveis de ambiente e em GitHub Secrets e Environments.
- Falhas de segurança devem ser comunicadas ao mantenedor por canal privado, nunca em issue pública.

## Licença

Todos os direitos reservados. Nenhuma licença de uso, cópia, modificação ou distribuição é concedida.
