# Order Service

API REST de pedidos com itens e controle de estoque, em .NET 10, ASP.NET Core, EF Core e PostgreSQL.

- Criar, consultar, confirmar, cancelar e listar pedidos, com JWT e autorização por cliente.
- Confirmação e cancelamento idempotentes e seguros sob concorrência: o estoque nunca baixa duas vezes nem fica negativo.
- As decisões técnicas, com as alternativas descartadas, estão em [docs/decisions.md](docs/decisions.md).

## Como rodar

Pré-requisito: Docker. Para rodar a API fora do Docker ou rodar os testes, também o SDK do .NET 10.

### Com Docker

```bash
docker compose up --build
```

A API sobe em http://localhost:8080, com as migrations aplicadas e os produtos de exemplo inseridos.

- Swagger UI: http://localhost:8080/swagger. Peça um token em `POST /auth/token` e cole o `accessToken` em **Authorize**.
- Prontidão: http://localhost:8080/health/ready.
- A chave do JWT tem um valor de demonstração. Para trocá-la, defina `JWT_KEY` com pelo menos 32 caracteres antes de subir: `JWT_KEY=... docker compose up` no bash, ou `$env:JWT_KEY="..."; docker compose up` no PowerShell.
- `docker compose down -v` apaga os dados.
- As portas 8080 e 5432 são publicadas só em `127.0.0.1`. Um PostgreSQL local na porta 5432 conflita com o do compose.

### Localmente, com o banco no Docker

```bash
docker compose up db
dotnet run --project src/OrderService.Api
```

Em Development, a API usa o banco em `localhost:5432`, aplica as migrations, insere os produtos de exemplo e liga o Swagger UI, na mesma porta 8080.

## Usuários de demonstração

| Usuário | Senha | Papel | customerId |
| --- | --- | --- | --- |
| `alice` | `alice123` | cliente | `01970000-0000-7000-8000-000000000101` |
| `bob` | `bob123` | cliente | `01970000-0000-7000-8000-000000000102` |
| `admin` | `admin123` | admin | qualquer cliente |

> **Atenção ao `customerId`.** Para um cliente, o `customerId` do pedido precisa ser o do próprio token; outro valor responde **403**. Um cliente só vê, confirma, cancela e lista os próprios pedidos, e o pedido de outro cliente responde 404. Para testar livremente, use o `admin`, que age por qualquer cliente.

## Produtos de exemplo

| Id | Produto | Preço | Estoque |
| --- | --- | --- | --- |
| `01970000-0000-7000-8000-000000000001` | Mechanical keyboard | 349.90 BRL | 50 |
| `01970000-0000-7000-8000-000000000002` | Wireless mouse | 129.90 BRL | 100 |
| `01970000-0000-7000-8000-000000000003` | 27-inch monitor | 1899.00 BRL | 10 |
| `01970000-0000-7000-8000-000000000004` | USB-C dock | 499.00 BRL | 1 |

> **Atenção à moeda.** Todos os produtos de exemplo estão em **BRL**. O pedido informa a moeda em `currency`, e ela precisa ser a dos produtos: um pedido em outra moeda responde **422** `Order.CurrencyMismatch`. Todos os exemplos usam `BRL`.

O dock tem estoque 1 para demonstrar a disputa pela última unidade.

## Usando a API

### Pelo arquivo .http

O [OrderService.Api.http](OrderService.Api.http) percorre o fluxo inteiro, de cima para baixo, sem editar nada: tokens, criar, consultar, confirmar, repetir a confirmação, cancelar, listar, a disputa pelo último dock, os erros e a idempotência. Abra no Visual Studio ou no VS Code com a extensão REST Client.

### Pelo terminal

Com `curl` e `jq`:

```bash
TOKEN=$(curl -s -X POST http://localhost:8080/auth/token -H "Content-Type: application/json" \
  -d '{"username":"alice","password":"alice123"}' | jq -r .accessToken)

curl -s -X POST http://localhost:8080/orders -H "Authorization: Bearer $TOKEN" -H "Content-Type: application/json" \
  -d '{"customerId":"01970000-0000-7000-8000-000000000101","currency":"BRL","items":[{"productId":"01970000-0000-7000-8000-000000000001","quantity":2}]}'

curl -s -X POST http://localhost:8080/orders/<id do pedido>/confirm -H "Authorization: Bearer $TOKEN"
```

### Endpoints

Todos, menos `POST /auth/token`, exigem `Authorization: Bearer <token>`; sem ele, a resposta é 401, que a tabela não repete.

| Endpoint | Sucesso | Erros |
| --- | --- | --- |
| `POST /auth/token` | 200 com `accessToken` e `expiresIn` | 400, 401 |
| `POST /orders` | 201 com `Location` e o pedido | 400, 403, 422 |
| `POST /orders/{id}/confirm` | 200 com o pedido, inclusive na repetição | 404, 409 |
| `POST /orders/{id}/cancel` | 200 com o pedido, inclusive na repetição | 404 |
| `GET /orders/{id}` | 200 com o pedido e os itens | 404 |
| `GET /orders?customerId=&status=&from=&to=&page=&pageSize=` | 200 com `items`, `page`, `pageSize` e `totalCount` | 400, 403 |
| `GET /products` | 200 com Id, nome, preço, moeda e estoque | nenhum além do 401 |

- **Listagem:** do mais novo para o mais antigo. `page` começa em 1; `pageSize` vai de 1 a 100, com padrão 20. `from` (inclusivo) e `to` (exclusivo) são datas ISO 8601 com fuso, como `2026-12-01T00:00:00-03:00` ou `2026-12-01T03:00:00Z`. Num fuso positivo, escreva o `+` como `%2B` (`2026-12-01T00:00:00%2B01:00`): numa query string, o `+` vira espaço. Data sem fuso responde 400, porque seria lida no fuso do servidor. `status` aceita um status por vez, pelo nome (`Placed`, `Confirmed`, `Canceled`); lista ou número responde 400.
- **Idempotência na criação:** o cabeçalho `Idempotency-Key`, opcional e com até 64 caracteres, faz o reenvio do mesmo pedido devolver o mesmo pedido, com 201 e `Idempotent-Replayed: true`. A mesma chave com outro conteúdo responde 422. O cabeçalho presente e vazio responde 400.
- **Erros:** sempre `ProblemDetails`, com `traceId` (o mesmo do log) e um `code` em todos os casos abaixo, menos o 400 e o 401 por falta de token:

| Status | Quando | `code` |
| --- | --- | --- |
| 400 | Formato inválido: campo ausente, Id vazio, moeda fora de três letras maiúsculas, quantidade fora de 1 a 10.000, mais de 100 itens, `Idempotency-Key` vazia ou com mais de 64 caracteres, filtro inválido | (lista em `errors`) |
| 401 | Sem token ou com token inválido; no login, usuário ou senha errados | `Auth.InvalidCredentials` (login) |
| 403 | Cliente agindo por outro `customerId` | `Auth.Forbidden` |
| 404 | Pedido inexistente ou de outro cliente | `Order.NotFound` |
| 409 | Confirmar pedido cancelado | `Order.InvalidTransition` |
| 409 | Estoque acabou entre a criação e a confirmação | `Stock.NoLongerAvailable` |
| 422 | Pedido sem itens, produto inexistente, moeda diferente, estoque insuficiente | `Order.EmptyItems`, `Product.NotFound`, `Order.CurrencyMismatch`, `Stock.Insufficient` |
| 422 | `Idempotency-Key` reutilizada com outro conteúdo | `Idempotency.KeyReused` |

## Testes

> `dotnet test` na solução inteira exige o **Docker rodando**: os testes de integração sobem um PostgreSQL real com Testcontainers.

```bash
dotnet test                                   # unidade e integração, com o Docker rodando
dotnet test tests/OrderService.Domain.Tests   # só os testes de unidade, sem dependências
```

- `OrderService.Domain.Tests`: regras do pedido, máquina de estados, `Money` e `Currency`.
- `OrderService.Api.IntegrationTests`: cada endpoint pela API inteira, contra o PostgreSQL, inclusive autorização, persistência e concorrência. Os testes da pasta `Concurrency` (confirmações e cancelamentos paralelos, disputa pela última unidade, confirmar e cancelar juntos, criações paralelas com a mesma `Idempotency-Key`) rodam 20 vezes seguidas num job próprio do CI.

## Arquitetura

| Projeto | Papel |
| --- | --- |
| `OrderService.Domain` | `Order`, `OrderItem`, `Product`, `Money`, `Currency`, regras e erros de domínio. Não depende de nada. |
| `OrderService.Application` | Um handler por caso de uso e as portas que a Infrastructure implementa. |
| `OrderService.Infrastructure` | EF Core, mapeamentos, migrations e os `UPDATE` condicionais. |
| `OrderService.Api` | Controllers finos, JWT, `ProblemDetails`, OpenAPI e a composição. |

Comandos e consultas ficam separados (CQRS leve, sem mediator): criar, confirmar e cancelar passam pelo agregado `Order`, com as regras no domínio e a escrita numa transação; consultar e listar projetam direto para DTO, sem carregar o agregado. É o mesmo banco e o mesmo `DbContext`.

### Estados do pedido

```mermaid
stateDiagram-v2
    direction LR
    [*] --> Placed: POST /orders
    Placed --> Confirmed: confirm (baixa o estoque)
    Placed --> Canceled: cancel (estoque intocado)
    Confirmed --> Canceled: cancel (devolve o estoque)
    Confirmed --> Confirmed: confirm de novo (200, sem efeito)
    Canceled --> Canceled: cancel de novo (200, sem efeito)
    Canceled --> [*]
```

Confirmar um pedido cancelado responde 409 `Order.InvalidTransition`.

### Fluxo da confirmação

```mermaid
flowchart TD
    A[POST /orders/id/confirm] --> R["Lê o pedido<br/>Não existe ou é de outro cliente: 404<br/>Já Confirmed: 200, sem escrever<br/>Canceled: 409"]
    R -- Placed --> B
    subgraph TX [Uma transação]
        B["UPDATE orders SET status = 'Confirmed'<br/>WHERE id = @id AND status = 'Placed'"]
        B --> C{1 linha afetada?}
        C -- sim --> D["Baixa o estoque de cada item<br/>WHERE available_quantity >= @qty<br/>(itens em ordem de ProductId)"]
        D --> E{Todos baixaram?}
    end
    C -- não --> F["Relê o pedido e decide de novo<br/>Confirmed: 200 (repetição)<br/>Canceled: 409"]
    E -- não --> G["ROLLBACK<br/>O status volta a Placed<br/>409 Stock.NoLongerAvailable"]
    E -- sim --> H[COMMIT e 200 com o pedido]
```

O status é decidido antes de o estoque ser tocado. Por isso duas confirmações do mesmo pedido nunca baixam o estoque duas vezes.

## Observações

- Uma rota inexistente chamada sem token responde 401, e não 404: toda requisição exige token por padrão, mesmo num caminho que não corresponde a nenhuma rota, e a autorização responde antes de o pipeline chegar ao 404.
- `Database:MigrateOnStartup`, `Database:SeedDemoData` e `OpenApi:Enabled` ficam desligadas por padrão e ligadas (`true`) em Development e no compose.
- Na primeira subida com banco novo, o log mostra um erro do EF Core (a consulta ao histórico de migrations antes de a tabela existir) e dois avisos do Data Protection. São inofensivos.
- Clientes que pedem HTML (`Accept: text/html`) recebem os erros sem corpo como texto simples.
