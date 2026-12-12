# Order Service

API REST de pedidos com controle de estoque, feita em .NET 10 com ASP.NET Core, EF Core e PostgreSQL.

Com ela você cria, consulta, confirma, cancela e lista pedidos. O acesso é por JWT, e cada cliente enxerga só os próprios pedidos. O ponto central é a concorrência: confirmar ou cancelar o mesmo pedido mais de uma vez, mesmo em requisições simultâneas, não repete o efeito. O estoque nunca baixa duas vezes nem fica negativo.

As decisões técnicas, com as alternativas descartadas e o motivo de cada escolha, estão em [docs/decisions.md](docs/decisions.md).

## Como rodar

Para subir a API, basta o Docker. Para rodá-la fora do Docker ou executar os testes, instale também o SDK do .NET 10.

### Com Docker

```bash
docker compose up --build
```

A API sobe em http://localhost:8080, já com as migrations aplicadas e os produtos de exemplo cadastrados.

- **Swagger UI:** http://localhost:8080/swagger. Peça um token em `POST /auth/token`, clique em **Authorize** e cole o `accessToken`.
- **Prontidão:** http://localhost:8080/health/ready.
- **Chave do JWT:** vem com um valor de demonstração. Para usar outra, defina `JWT_KEY` com pelo menos 32 caracteres antes de subir: `JWT_KEY=... docker compose up` no bash, ou `$env:JWT_KEY="..."; docker compose up` no PowerShell.
- **Apagar os dados:** `docker compose down -v`.
- **Portas:** a 8080 e a 5432 são publicadas só em `127.0.0.1`. Se você já tem um PostgreSQL local na 5432, ele vai conflitar com o do compose.

### Localmente, com o banco no Docker

```bash
docker compose up db
dotnet run --project src/OrderService.Api
```

Em Development, a API se conecta ao banco em `localhost:5432`, aplica as migrations, cadastra os produtos de exemplo e liga o Swagger UI. A porta continua sendo a 8080.

## Usuários de demonstração

| Usuário | Senha | Papel | customerId |
| --- | --- | --- | --- |
| `alice` | `alice123` | cliente | `01970000-0000-7000-8000-000000000101` |
| `bob` | `bob123` | cliente | `01970000-0000-7000-8000-000000000102` |
| `admin` | `admin123` | admin | qualquer cliente |

> **Atenção ao `customerId`.** Um cliente só cria pedidos em nome próprio: o `customerId` do pedido precisa ser o mesmo do token, senão a resposta é **403**. Ele também só vê, confirma, cancela e lista os próprios pedidos. O pedido de outro cliente responde 404, como se não existisse. Para testar sem essas restrições, use o `admin`, que pode agir por qualquer cliente.

## Produtos de exemplo

| Id | Produto | Preço | Estoque |
| --- | --- | --- | --- |
| `01970000-0000-7000-8000-000000000001` | Mechanical keyboard | 349.90 BRL | 50 |
| `01970000-0000-7000-8000-000000000002` | Wireless mouse | 129.90 BRL | 100 |
| `01970000-0000-7000-8000-000000000003` | 27-inch monitor | 1899.00 BRL | 10 |
| `01970000-0000-7000-8000-000000000004` | USB-C dock | 499.00 BRL | 1 |

> **Atenção à moeda.** Todos os produtos de exemplo estão em **BRL**. O pedido informa a moeda no campo `currency`, e ela precisa ser a mesma dos produtos. Um pedido em outra moeda responde **422** `Order.CurrencyMismatch`. Por isso todos os exemplos deste README e do arquivo `.http` usam `BRL`.

O dock tem uma unidade só em estoque, de propósito, para mostrar a disputa pela última unidade.

## Usando a API

### Pelo arquivo .http

O [OrderService.Api.http](OrderService.Api.http) percorre o fluxo inteiro, de cima para baixo, sem precisar editar nada: tokens, criação, consulta, confirmação, confirmação repetida, cancelamento, listagem, a disputa pelo último dock, os casos de erro e a idempotência. Abra no Visual Studio ou no VS Code com a extensão REST Client.

### Pelo terminal

Com `curl` e `jq`, o fluxo básico fica assim:

```bash
TOKEN=$(curl -s -X POST http://localhost:8080/auth/token -H "Content-Type: application/json" \
  -d '{"username":"alice","password":"alice123"}' | jq -r .accessToken)

curl -s -X POST http://localhost:8080/orders -H "Authorization: Bearer $TOKEN" -H "Content-Type: application/json" \
  -d '{"customerId":"01970000-0000-7000-8000-000000000101","currency":"BRL","items":[{"productId":"01970000-0000-7000-8000-000000000001","quantity":2}]}'

curl -s -X POST http://localhost:8080/orders/<id do pedido>/confirm -H "Authorization: Bearer $TOKEN"
```

No último comando, troque `<id do pedido>` pelo `id` que a criação devolveu.

### Endpoints

Todos os endpoints, exceto `POST /auth/token`, exigem o cabeçalho `Authorization: Bearer <token>`. Sem ele a resposta é 401, e por isso esse código não aparece na tabela.

| Endpoint | Sucesso | Erros |
| --- | --- | --- |
| `POST /auth/token` | 200 com `accessToken` e `expiresIn` | 400, 401 |
| `POST /orders` | 201 com `Location` e o pedido | 400, 403, 422 |
| `POST /orders/{id}/confirm` | 200 com o pedido, inclusive na repetição | 404, 409 |
| `POST /orders/{id}/cancel` | 200 com o pedido, inclusive na repetição | 404 |
| `GET /orders/{id}` | 200 com o pedido e os itens | 404 |
| `GET /orders?customerId=&status=&from=&to=&page=&pageSize=` | 200 com `items`, `page`, `pageSize` e `totalCount` | 400, 403 |
| `GET /products` | 200 com Id, nome, preço, moeda e estoque | nenhum |

#### Listagem

- Os pedidos vêm do mais novo para o mais antigo.
- `page` começa em 1. `pageSize` vai de 1 a 100, e o padrão é 20.
- `from` é inclusivo e `to` é exclusivo. Os dois são datas ISO 8601 com fuso, como `2026-12-01T00:00:00-03:00` ou `2026-12-01T03:00:00Z`. Uma data sem fuso responde 400, porque seria lida no fuso do servidor.
- O banco guarda as datas com precisão de microssegundos, e a comparação também: uma fração menor que isso em `from` ou `to`, como `.0000005`, é descartada.
- Num fuso positivo, escreva o `+` como `%2B` (`2026-12-01T00:00:00%2B01:00`), porque numa query string o `+` vira espaço.
- `status` aceita um status por vez, pelo nome: `Placed`, `Confirmed` ou `Canceled`. Uma lista ou um número responde 400. `Draft` também é aceito, mas nenhum pedido fica nesse estado, então a lista volta vazia.

#### Idempotência na criação

O cabeçalho `Idempotency-Key` é opcional e aceita até 64 caracteres. Com ele, reenviar o mesmo pedido devolve o pedido que já foi criado, com 201 e o cabeçalho `Idempotent-Replayed: true`, em vez de criar outro. A mesma chave com outro conteúdo responde 422, e o cabeçalho presente mas vazio responde 400.

#### Erros

Os erros vêm sempre como `ProblemDetails`, com um `traceId` igual ao do log, para facilitar o rastreio. Os erros de regra (422), conflito (409), permissão (403) e pedido não encontrado (404) trazem também um `code`, assim como o 401 do login. Os demais não trazem: o 400 lista os problemas em `errors`, e os outros têm só o status e o `traceId`.

| Status | Quando | `code` |
| --- | --- | --- |
| 400 | O request está fora do formato: campo ausente, Id vazio, moeda que não tem três letras maiúsculas, quantidade fora de 1 a 10.000 ou escrita como texto (`"2"`), mais de 100 itens, `Idempotency-Key` vazia ou com mais de 64 caracteres, filtro de listagem inválido | (lista em `errors`) |
| 401 | Token ausente ou inválido; no login, usuário ou senha errados | `Auth.InvalidCredentials` (só no login) |
| 403 | Um cliente agindo por outro `customerId` | `Auth.Forbidden` |
| 404 | O pedido não existe ou é de outro cliente | `Order.NotFound` |
| 404 | O Id na rota não é um Guid, como em `/orders/abc`: nenhuma rota corresponde | nenhum |
| 409 | Confirmar um pedido cancelado | `Order.InvalidTransition` |
| 409 | O estoque acabou entre a criação e a confirmação | `Stock.NoLongerAvailable` |
| 413 | O corpo da requisição passa do limite do servidor, de cerca de 30 MB | nenhum |
| 422 | Pedido sem itens, produto inexistente, moeda diferente da dos produtos ou estoque insuficiente | `Order.EmptyItems`, `Product.NotFound`, `Order.CurrencyMismatch`, `Stock.Insufficient` |
| 422 | A mesma `Idempotency-Key` com outro conteúdo | `Idempotency.KeyReused` |
| 500 | Erro inesperado no servidor. A resposta não traz detalhes, e o `traceId` leva ao registro no log | nenhum |

## Testes

> `dotnet test` na solução inteira exige o **Docker rodando**, porque os testes de integração sobem um PostgreSQL real com Testcontainers. Os testes de unidade não dependem de nada.

```bash
dotnet test                                   # unidade e integração, com o Docker rodando
dotnet test tests/OrderService.Domain.Tests   # só os testes de unidade, sem dependências
```

- `OrderService.Domain.Tests` cobre as regras do pedido, a máquina de estados, `Money` e `Currency`.
- `OrderService.Api.IntegrationTests` testa cada endpoint pela API inteira, contra o PostgreSQL, incluindo autorização, persistência e concorrência.

Os testes da pasta `Concurrency` cobrem confirmações e cancelamentos em paralelo, a disputa pela última unidade, confirmar e cancelar ao mesmo tempo e criações paralelas com a mesma `Idempotency-Key`. Outros forçam uma requisição a perder a corrida, segurando a linha no banco até ela esperar, e procuram deadlock entre pedidos com os mesmos produtos. No CI, eles rodam 20 vezes seguidas num job próprio, para garantir que não são instáveis.

## Arquitetura

São quatro projetos, e as dependências apontam para o domínio:

| Projeto | Papel |
| --- | --- |
| `OrderService.Domain` | `Order`, `OrderItem`, `Product`, `Money`, `Currency`, as regras e os erros de domínio. Não depende de nada. |
| `OrderService.Application` | Um handler por caso de uso e as portas (interfaces) que a Infrastructure implementa. |
| `OrderService.Infrastructure` | EF Core, mapeamentos, migrations e os `UPDATE` condicionais que protegem o status e o estoque. |
| `OrderService.Api` | Controllers finos, JWT, `ProblemDetails`, OpenAPI e a composição das dependências. |

A Application faz separação de comandos e consultas (CQRS leve, sem mediator). Criar, confirmar e cancelar passam pelo agregado `Order`: as regras ficam no domínio, e a escrita acontece numa transação. Consultar e listar projetam direto para DTO, sem carregar o agregado. Os dois lados usam o mesmo banco e o mesmo `DbContext`.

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

O status muda antes de o estoque ser tocado. É isso que impede duas confirmações do mesmo pedido de baixarem o estoque duas vezes: só uma consegue fazer o `UPDATE` do status, e a outra relê o pedido e responde pelo estado atual.

## Observações

- Uma rota que não existe, chamada sem token, responde 401, e não 404. Toda requisição exige token por padrão, mesmo num caminho que não corresponde a nenhuma rota, e a autorização responde antes de o pipeline chegar ao 404.
- As configurações `Database:MigrateOnStartup`, `Database:SeedDemoData` e `OpenApi:Enabled` vêm desligadas por padrão e ficam ligadas (`true`) em Development e no compose.
- Na primeira subida com um banco novo, o log mostra um erro do EF Core e dois avisos do Data Protection. O erro é a consulta ao histórico de migrations antes de a tabela existir. Nada disso afeta o funcionamento.
- Um cliente que aceita só HTML (`Accept: text/html`) recebe como texto simples, e não como `ProblemDetails`, os erros que não passam por um endpoint, como o 404 de uma rota que não existe e o 405 de um método errado.
