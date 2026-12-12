# Decisões técnicas

Registro das decisões no formato ADR: contexto, decisão, alternativas descartadas e consequências. No fim, o que ficou de fora e a evolução prevista.

## ADR-001: Quatro camadas e separação de comandos e consultas, sem mediator

**Contexto.** O enunciado pede Domain, Application, Infrastructure e API claramente separados. Os casos de uso são poucos: criar, confirmar, cancelar, consultar e listar pedidos, além do login e dos produtos.

**Decisão.**

- Um projeto por camada, com as referências apontando para dentro. A Application define portas pequenas (`IOrderRepository`, `IStockGateway`, `IProductReader`, `IOrderQueries`, `IProductQueries`, `IIdempotencyStore`, `ITransactionRunner`), que a Infrastructure implementa com EF Core.
- Separação de comandos e consultas (CQRS leve, sem mediator): os comandos passam pelo agregado e escrevem numa transação; as consultas projetam direto para DTO, sem tracking. Mesmo banco, mesmo `DbContext`.
- Um handler por caso de uso, chamado direto pelo controller, que só traduz o `Result` para HTTP.
- `ITransactionRunner` é a única fronteira de transação: falha ou exceção desfaz tudo.

**Alternativas descartadas.** MediatR e pipeline de behaviors: indireção sem ganho para tão poucos casos de uso. Repositório genérico e `IUnitOfWork` próprio: o `DbContext` já é a unidade de trabalho. Teste de arquitetura com biblioteca: as referências entre projetos já impedem a dependência errada na compilação.

**Consequências.** A Application não enxerga EF Core nem ASP.NET; uma referência na direção errada não compila.

```mermaid
flowchart LR
    API["API<br/>Controllers, JWT, ProblemDetails"] --> APP["Application<br/>Handlers e portas"]
    APP --> DOM["Domain<br/>Order, OrderItem, Money"]
    INF["Infrastructure<br/>EF Core, migrations, SQL"] -- implementa as portas --> APP
    INF --> DOM
    API -. registra a DI .-> INF
    INF --> PG[(PostgreSQL)]
```

## ADR-002: Domínio com agregado, value objects e Result tipado

**Contexto.** As regras de criação e a máquina de estados precisam ficar num lugar só, testáveis sem banco.

**Decisão.**

- `Order` nasce só por `Order.Place`, que devolve `Result<Order>`: pelo menos um item, quantidade maior que zero, itens repetidos consolidados, produto existente, mesma moeda e quantidade dentro do estoque lido. O total é calculado pelo agregado.
- O pedido nasce `Placed`; `Draft` fica na enumeração porque o enunciado o lista.
- `Confirm()` e `Cancel()` aplicam a máquina de estados; repetir uma operação já feita não muda nada. A transição devolvida também diz o efeito no estoque: confirmar um pedido `Placed` baixa, cancelar um `Confirmed` devolve, e o handler só executa o que ela indica.
- `Currency` e `Money` são records imutáveis validados na construção; valor inválido é bug e lança exceção.
- Erro esperado é `Result` com código e tipo, que uma tabela única na API traduz para 422, 409, 404, 403 ou 401.

**Alternativas descartadas.** Nascer `Draft`: um estado sem regra própria. Reservar estoque na criação: pedido abandonado prenderia estoque. Exceções de negócio: o fluxo esperado ficaria invisível na assinatura.

**Consequências.** Cada regra tem teste de unidade, escrito antes do código, inclusive o código de erro que vira o `code` do `ProblemDetails`.

## ADR-003: PostgreSQL com EF Core, migrations e seed no startup

**Contexto.** O enunciado pede EF Core com migrations aplicadas automaticamente, num PostgreSQL.

**Decisão.**

- Nomes em snake_case, para o SQL escrito à mão dispensar aspas. `Money` como tipo complexo do EF Core, itens como `OwnsMany` do pedido e status como texto.
- Constraints como segunda barreira: estoque nunca negativo, quantidade positiva e status válido.
- Antes de a API aceitar requisições, um hosted service aplica as migrations e insere os produtos de exemplo, cada um ligado por configuração. Os produtos ficam fora das migrations e entram com `INSERT ... ON CONFLICT DO NOTHING`.

**Alternativas descartadas.** `HasData`: os produtos de exemplo iriam para qualquer ambiente com as migrations. Owned type para o `Money`: o tipo complexo existe para value objects, sem identidade.

**Consequências.** A única concessão do domínio ao EF é um construtor privado. Reiniciar a API não desfaz o estoque alterado pelos pedidos.

```mermaid
erDiagram
    orders ||--|{ order_items : contem
    products ||--o{ order_items : referenciado
    orders ||--o| idempotency_keys : criado_por
    products {
        uuid id PK
        text name
        numeric unit_price
        char currency
        int available_quantity "CHECK maior ou igual a 0"
    }
    orders {
        uuid id PK "Guid v7"
        uuid customer_id
        varchar status "CHECK valores validos"
        char currency
        numeric total
        timestamptz created_at
    }
    order_items {
        uuid order_id PK, FK
        uuid product_id PK, FK
        numeric unit_price
        int quantity "CHECK maior que 0"
    }
    idempotency_keys {
        text principal_id PK
        varchar idempotency_key PK
        bytea request_hash
        uuid order_id
    }
```

A ligação com `idempotency_keys` é lógica, sem chave estrangeira: a chave é gravada antes do pedido (ADR-005).

## ADR-004: Concorrência com UPDATE condicional, status antes do estoque

**Contexto.** Confirmar baixa o estoque, e cancelar um pedido confirmado devolve. Dez confirmações simultâneas do mesmo pedido não podem baixar o estoque dez vezes, e dois pedidos não podem levar a mesma última unidade.

**Decisão.**

- O agregado decide, mas quem grava é um `UPDATE` condicional: `UPDATE orders SET status = 'Confirmed' WHERE id = @id AND status = 'Placed'`. Uma linha afetada: a requisição venceu e segura a linha até o commit. Zero: outra chegou antes.
- O status muda antes do estoque, na mesma transação; só quem muda o status chega ao estoque.
- A baixa também é condicional (`available_quantity >= @qty`), em ordem de `ProductId` para evitar deadlock. Zero linhas desfaz tudo e responde 409 `Stock.NoLongerAvailable`.
- Zero linhas no status: o handler relê o pedido e decide de novo, uma vez, que basta porque o status só anda para frente. Repetir responde 200 sem escrever.
- O cancelamento devolve o estoque só quando a própria requisição tirou o pedido de `Confirmed`.

**Alternativas descartadas.** `xmin` ou coluna de versão: exige tratar `DbUpdateConcurrencyException` e repetir. `SELECT ... FOR UPDATE`: dois passos onde um basta. `Serializable`: retry em todos os fluxos. Estoque antes do status: confirmações do mesmo pedido disputariam o estoque.

**Consequências.** Testes disparam requisições reais em paralelo (10 confirmações do mesmo pedido, dois pedidos pela última unidade, confirmar e cancelar juntos) e outros fazem uma requisição perder de propósito, segurando a linha até `pg_blocking_pids` mostrar a espera. Um job do CI roda todos eles 20 vezes seguidas e falha se qualquer rodada falhar.

```mermaid
sequenceDiagram
    participant A as Requisição A
    participant DB as PostgreSQL
    participant B as Requisição B
    A->>DB: UPDATE status WHERE status = 'Placed'
    DB-->>A: 1 linha afetada
    B->>DB: o mesmo UPDATE
    Note over B,DB: B espera a linha ser liberada
    A->>DB: baixa o estoque
    A->>DB: COMMIT
    DB-->>B: 0 linhas afetadas
    B->>DB: relê o pedido
    DB-->>B: status = Confirmed
    Note over A: 200 com o pedido
    Note over B: 200, sem tocar no estoque
```

## ADR-005: Idempotency-Key opcional na criação

**Contexto.** Confirmar e cancelar são idempotentes pelo estado; criar não é. Um reenvio depois de uma queda de rede criaria dois pedidos.

**Decisão.**

- Cabeçalho `Idempotency-Key` opcional, até 64 caracteres, por usuário autenticado. Presente e vazio responde 400, em vez de criar sem idempotência em silêncio.
- Numa transação: gerar o Id, registrar a chave com `INSERT ... ON CONFLICT (principal_id, idempotency_key) DO NOTHING` e criar o pedido. Chave existente com o mesmo hash (SHA-256 do cliente, moeda e itens consolidados): 201 com o pedido atual e `Idempotent-Replayed: true`. Hash diferente: 422 `Idempotency.KeyReused`. Falha de regra desfaz a chave junto.
- Duas requisições simultâneas: a segunda espera no `INSERT` e responde pelo que a primeira gravou.

**Alternativas descartadas.** Consultar antes de inserir: duas requisições passariam juntas pela consulta. Guardar a resposta original: a Application conheceria HTTP, e o replay mostraria estado velho. Chave obrigatória: mais rígido que o enunciado.

**Consequências.** Vinte criações paralelas com a mesma chave geram um pedido só; dois testes seguram a chave numa transação para provar a espera.

```mermaid
flowchart TD
    A[POST /orders com Idempotency-Key] --> B
    subgraph TX [Uma transação]
        B["INSERT INTO idempotency_keys ...<br/>ON CONFLICT DO NOTHING"]
        B --> C{Inseriu a linha?}
        C -- sim --> D["Cria o pedido com o Id já gerado<br/>Valida produtos, moeda e estoque"]
        C -- não --> E["A chave já existia: compara o hash<br/>Mesmo pedido: 201 com o pedido<br/>e Idempotent-Replayed: true<br/>Pedido diferente: 422 Idempotency.KeyReused"]
    end
    D -- regra violada --> F["ROLLBACK e 422<br/>A linha da chave some junto"]
    D -- ok --> G[COMMIT e 201 com Location]
```

## ADR-006: Listagem paginada, com filtros opcionais e índices medidos

**Contexto.** `GET /orders` exige paginação e filtros por cliente, status e data de criação, e as consultas precisam ser eficientes.

**Decisão.**

- `page` a partir de 1 e `pageSize` de 1 a 100, com padrão 20. Os pedidos saem por `created_at DESC, id DESC`; o `id` desempata os criados no mesmo instante.
- Cada filtro é um `Where` só quando enviado, com projeção para um DTO sem itens e sem tracking. `from` inclusivo e `to` exclusivo, convertidos para UTC.
- `totalCount` por um `CountAsync` separado. Índices `(customer_id, created_at DESC, id DESC)` e `(created_at DESC, id DESC)`.

O `EXPLAIN ANALYZE`, com 202 mil pedidos gerados por `generate_series` e o SQL que o EF emite, capturado do log do PostgreSQL: as páginas usam os índices e param na vigésima linha (0,03 a 0,08 ms); sem o índice por cliente, a página fica 20 vezes mais lenta; um status raro sai em 0,9 ms pelo índice de data; a contagem sem filtro varre a tabela (16 ms).

**Alternativas descartadas.** Paginação por cursor: o enunciado pede página e tamanho. `COUNT(*) OVER()`: leria todas as linhas filtradas antes de devolver a página. Índice por status: o plano não mostrou ganho.

**Consequências.** Com a tabela crescendo, pesam a contagem sem filtro e o `OFFSET` das páginas fundas; o passo seguinte seria contagem estimada ou cursor.

## ADR-007: Erros, validação e autorização

**Contexto.** Quem chama a API precisa distinguir formato (400), regra (422), conflito (409), não encontrado (404) e sem permissão (403), num formato único.

**Decisão.**

- Formato na borda, com DataAnnotations: Ids obrigatórios, moeda com três letras, quantidade de 1 a 10.000, até 100 itens. "Pelo menos um item" é regra do domínio (422).
- Na query string, um binder estrito: status só pelo nome e data só ISO 8601 com fuso. O binder padrão aceitava `status=Placed,Confirmed`, que o `Enum.Parse` lê como um OU de bits e vira `Canceled`, e datas sem fuso, lidas no fuso do servidor.
- Todo erro em `ProblemDetails` (RFC 9457) com `traceId`, o mesmo do log, e `code` nos erros de domínio. Exceção inesperada é registrada e vira 500 sem detalhes.
- Autorização no handler, pelo `Requester` do token. Cliente agindo por outro `customerId`: 403. Pedido de outro cliente: 404, como um Id inexistente. O admin pode tudo.

**Alternativas descartadas.** Autorização por atributo: a regra depende do payload e do dono do pedido. 403 para pedido de outro cliente: confirmaria que o Id existe. Ler data sem fuso como UTC: quem pensou no horário local receberia outra janela, sem aviso.

**Consequências.** O controller não tem regra; os testes cobrem cada 400, cada 422, o 403 e o isolamento entre os clientes.

## ADR-008: JWT com usuários de demonstração e token exigido por padrão

**Contexto.** O enunciado pede JWT e autorização básica, e não há provedor de identidade.

**Decisão.**

- `POST /auth/token` devolve um JWT HS256 com `sub` (o `customerId`), `role`, `iss` e `aud`, válido por 60 minutos. Dois clientes e um admin na configuração fazem o papel do provedor; a senha é comparada em tempo constante.
- Toda rota exige token por padrão, menos as anônimas (token, health checks, OpenAPI).
- Chave de pelo menos 32 bytes, fora do `appsettings.json`; sem ela, a API não sobe.

**Alternativas descartadas.** `[Authorize]` em cada controller: um controller novo sem o atributo ficaria aberto. RS256: compensa quando outro serviço valida sem emitir.

**Consequências.** Rota inexistente sem token responde 401, não 404. Tokens de outro emissor, audiência ou algoritmo são recusados, cada caso com teste.

## ADR-009: Unidade no domínio, integração com PostgreSQL real

**Contexto.** O que mais importa testar depende do PostgreSQL: `UPDATE` condicional sob concorrência, `ON CONFLICT`, constraints e transações.

**Decisão.**

- Domínio em TDD, com testes de unidade sem dependências.
- Integração com `WebApplicationFactory` e PostgreSQL real via Testcontainers, um container para a suíte; cada teste cria os próprios dados, e ninguém limpa o banco.
- Handlers cobertos pela integração, sem mocks. xUnit v3 e Shouldly.

**Alternativas descartadas.** Provider em memória e SQLite: não reproduzem o SQL, as transações nem as constraints do PostgreSQL.

**Consequências.** `dotnet test` na solução exige o Docker rodando. Os testes de unidade rodam sozinhos.

## ADR-010: Entrega e operação

**Contexto.** Quem clona o repositório precisa subir tudo com um comando e explorar a API sem montar requisições à mão.

**Decisão.**

- .NET 10 (LTS), com o `global.json` exigindo o SDK 10.0.100 ou uma feature band mais nova do 10.0, warnings como erro e versões centralizadas.
- Imagem em dois estágios, `aspnet:10.0`, sem root. O compose sobe banco e API com `service_healthy` e segredos de demonstração com valor padrão, sem `.env`.
- `/health/live` e `/health/ready`; logs JSON com Serilog, uma linha por requisição.
- OpenAPI nativo e Swagger UI com o esquema Bearer, ligados por `OpenApi:Enabled`.
- CI a cada push: build e testes, subida pelo compose e os testes de concorrência 20 vezes.

**Alternativas descartadas.** Swashbuckle completo: duplicaria o gerador nativo. Retry de conexão na subida: o `service_healthy` resolve a ordem. OpenAPI sempre ligado: exporia a API em qualquer ambiente.

**Consequências.** Na primeira subida aparecem um log de erro do EF Core (o histórico de migrations consultado antes de existir) e dois avisos do Data Protection, inofensivos.

## O que ficou de fora

- MediatR, AutoMapper e repositório genérico (ADR-001): mapeamento explícito de poucos DTOs é mais claro e conferido na compilação.
- Retry automático de banco: a concorrência não depende de repetir.
- Eventos de domínio: nenhum consumidor dentro do processo; quando houver integração, viram eventos na outbox (ver Evolução).
- Provedor de identidade real e refresh token: o enunciado pede JWT simples.
- Rate limiting e cache: sem requisito nem medição que os justifique.
- Validade e limpeza das chaves de idempotência: a tabela é pequena neste volume.
- Ids fortemente tipados e imagem chiseled: ganho pequeno para o tamanho do projeto.

## Evolução

| Item | Onde entraria | Por que não entrou |
| --- | --- | --- |
| Mensageria com outbox transacional | Eventos `OrderConfirmed` e `OrderCanceled` gravados na outbox dentro do bloco do `ITransactionRunner` da confirmação e do cancelamento, publicados após o commit | Nenhum serviço consome eventos hoje |
| Microsserviços | Fronteira entre pedidos e estoque, com saga: o pedido pede a baixa e compensa se ela falhar | Com um banco, uma transação resolve |
| OpenTelemetry | Traces e métricas no `Program.cs`; o `traceId` dos erros já é o W3C | O log com trace id basta aqui |
| Versionamento de API | Prefixo de rota ou cabeçalho, na primeira mudança incompatível | Um só contrato, sem quebra |
| Teste de carga | Confirmações concorrentes e listagem, no volume do `EXPLAIN ANALYZE` | Correção provada; capacidade não pedida |
| Reserva de estoque na criação | Reservas com expiração, convertidas em baixa na confirmação | O enunciado baixa na confirmação |
