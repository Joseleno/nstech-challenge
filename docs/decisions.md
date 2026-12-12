# Decisões técnicas

Decisões no formato ADR: contexto, decisão, alternativas descartadas e consequências. No fim, o que ficou de fora e a evolução prevista.

## ADR-001: Quatro camadas e separação de comandos e consultas, sem mediator

**Contexto.** O enunciado pede Domain, Application, Infrastructure e API separados, para poucos casos de uso: pedidos, login e produtos.

**Decisão.**

- Um projeto por camada, com as referências apontando para dentro. As portas ficam na Application; a Infrastructure implementa as de dados e de transação, e a Api, as de autenticação (`ITokenIssuer`, `IUserDirectory`).
- Separação de comandos e consultas (CQRS leve, sem mediator): os comandos passam pelo agregado numa transação; as consultas projetam direto para DTO, sem tracking.
- Um handler por caso de uso. O `ITransactionRunner` é a única fronteira de transação.

**Alternativas descartadas.** MediatR: indireção sem ganho para tão poucos casos de uso. Repositório genérico e `IUnitOfWork` próprio: o `DbContext` já é a unidade de trabalho. Teste de arquitetura com biblioteca: as referências entre projetos já barram a dependência errada.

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

- `Order.Place` é o único jeito de criar um pedido: valida itens, produtos, moeda e estoque, consolida itens repetidos e calcula o total. O pedido nasce `Placed`; `Draft` existe só porque o enunciado o lista.
- `Confirm()` e `Cancel()` aplicam a máquina de estados, e repetir uma operação não muda nada. A transição diz se o estoque baixa ou volta, e o handler só executa.
- `Money` e `Currency` são imutáveis, e valor inválido lança exceção. Erro esperado é `Result` com código e tipo, traduzido para HTTP numa tabela única.

**Alternativas descartadas.** Nascer `Draft`: um estado sem regra própria. Reservar estoque na criação: pedido abandonado prenderia estoque. Exceções de negócio: o fluxo esperado ficaria fora da assinatura.

**Consequências.** Cada regra tem teste de unidade escrito antes do código, inclusive o código de erro.

## ADR-003: PostgreSQL com EF Core, migrations e seed no startup

**Contexto.** O enunciado pede EF Core com migrations aplicadas automaticamente, num PostgreSQL.

**Decisão.**

- Nomes em snake_case, para o SQL escrito à mão dispensar aspas. `Money` como tipo complexo, itens como `OwnsMany` e status como texto.
- Constraints como segunda barreira: estoque nunca negativo, quantidade positiva e status válido.
- Na subida, um hosted service aplica as migrations e insere os produtos de exemplo, que ficam fora das migrations. Cada passo é ligado por configuração.

**Alternativas descartadas.** `HasData`: os produtos de exemplo iriam com as migrations para qualquer ambiente. Owned type para o `Money`: o tipo complexo é o recurso feito para value objects.

**Consequências.** A única concessão do domínio ao EF é um construtor privado. A tabela de idempotência não tem chave estrangeira para o pedido, porque a chave é gravada antes dele (ADR-005).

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

## ADR-004: Concorrência com UPDATE condicional, status antes do estoque

**Contexto.** Confirmar baixa o estoque, e cancelar um pedido confirmado devolve. Confirmações simultâneas não podem baixar o estoque duas vezes, nem dois pedidos levar a mesma última unidade.

**Decisão.**

- O agregado decide, e quem grava é um `UPDATE` condicional: `UPDATE orders SET status = 'Confirmed' WHERE id = @id AND status = 'Placed'`. Uma linha afetada: a requisição venceu e segura a linha até o commit. Zero: outra chegou antes; o handler relê o pedido e decide de novo, uma vez, porque o status só anda para frente.
- O status muda antes do estoque, na mesma transação: só quem mudou o status toca o estoque.
- A baixa também é condicional (`available_quantity >= @qty`), em ordem de `ProductId`, sem ciclo de espera entre transações. Um item sem estoque desfaz tudo e responde 409 `Stock.NoLongerAvailable`.

**Alternativas descartadas.** `xmin` ou coluna de versão: exige tratar `DbUpdateConcurrencyException` e repetir. `SELECT ... FOR UPDATE`: dois passos onde um basta. `Serializable`: retry em todos os fluxos. Estoque antes do status: confirmações do mesmo pedido disputariam o estoque.

**Consequências.** Os testes disparam requisições em paralelo, forçam uma requisição a perder a corrida (`pg_blocking_pids` confirma a espera) e procuram deadlock entre pedidos com os mesmos produtos. O CI os roda 20 vezes seguidas.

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

**Contexto.** Confirmar e cancelar são idempotentes pelo estado; criar não é, e um reenvio depois de uma queda de rede criaria dois pedidos.

**Decisão.**

- Cabeçalho `Idempotency-Key` opcional, até 64 caracteres, por usuário. Presente e vazio responde 400.
- Numa transação: gerar o Id, registrar a chave com `INSERT ... ON CONFLICT DO NOTHING` e criar o pedido. Mesma chave e mesmo conteúdo (hash SHA-256): 201 com `Idempotent-Replayed: true`. Outro conteúdo: 422 `Idempotency.KeyReused`. Falha de regra desfaz a chave junto.
- Uma requisição simultânea com a mesma chave espera no `INSERT` e responde pelo que a primeira gravou.

**Alternativas descartadas.** Consultar antes de inserir: duas requisições passariam juntas pela consulta. Guardar a resposta original: a Application conheceria HTTP, e o replay mostraria estado velho. Chave obrigatória: mais rígido que o enunciado.

**Consequências.** Vinte criações paralelas com a mesma chave geram um pedido só.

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

**Contexto.** `GET /orders` pede paginação e filtros por cliente, status e data, com consultas eficientes.

**Decisão.**

- `page` a partir de 1 e `pageSize` de 1 a 100 (padrão 20), na ordem `created_at DESC, id DESC`. Cada filtro vira um `Where` só quando enviado, e o `totalCount` vem de um `CountAsync` separado.
- Índices `(customer_id, created_at DESC, id DESC)` e `(created_at DESC, id DESC)`, medidos com `EXPLAIN ANALYZE` do SQL que o EF emite: 202 mil pedidos de cerca de 2 mil clientes ao longo de um ano, status em terços, cache quente. As páginas param na vigésima linha (0,03 a 0,08 ms) e ficam 20 vezes mais lentas sem o índice por cliente; a contagem sem filtro varre a tabela (16 ms).

**Alternativas descartadas.** Cursor: o enunciado pede página e tamanho. `COUNT(*) OVER()`: leria todas as linhas filtradas. Índice por status: com status em terços, o índice de data basta; num status raro (665 em 202 mil), a página cairia de 0,9 ms para menos de 0,1 ms, ganho que não paga um índice a mais em toda escrita.

**Consequências.** Com a tabela crescendo, pesam a contagem sem filtro e o `OFFSET` das páginas fundas; o passo seguinte seria contagem estimada ou cursor.

## ADR-007: Erros, validação e autorização

**Contexto.** Quem chama a API precisa distinguir formato (400), regra (422), conflito (409), não encontrado (404) e sem permissão (403), num formato só.

**Decisão.**

- Formato na borda: DataAnnotations, JSON estrito (número escrito como texto é recusado, e a mensagem não mostra tipos internos) e binder estrito na query string. "Pelo menos um item" é regra do domínio, com 422.
- Todo erro em `ProblemDetails` com o `traceId` do log, e `code` nos erros de domínio. Uma requisição que o servidor recusa mantém o status, como o 413; exceção inesperada vira 500 sem detalhes.
- Autorização no handler: cliente agindo por outro `customerId` recebe 403, e o pedido de outro cliente responde 404. O admin pode tudo.

**Alternativas descartadas.** Autorização por atributo: a regra depende do payload e do dono do pedido. 403 para pedido de outro cliente: confirmaria que o Id existe. Binder padrão: lia `status=Placed,Confirmed` como um OU de bits e data sem fuso no fuso do servidor.

**Consequências.** O controller não tem regra. Os testes cobrem cada 400 e cada 422, o 403, o isolamento entre clientes e o formato dos erros.

## ADR-008: JWT com usuários de demonstração e token exigido por padrão

**Contexto.** O enunciado pede JWT e autorização básica, e não há provedor de identidade.

**Decisão.**

- `POST /auth/token` devolve um JWT HS256 de 60 minutos com `sub` (o `customerId`), `role`, `iss` e `aud`. Dois clientes e um admin na configuração fazem o papel do provedor, e a senha é comparada em tempo constante.
- Toda rota exige token, menos o login, os health checks e o OpenAPI. O token precisa de um `sub` que seja Guid e de uma role conhecida.
- Chave de pelo menos 32 bytes, fora do `appsettings.json`; sem ela, a API não sobe.

**Alternativas descartadas.** `[Authorize]` em cada controller: um controller novo sem o atributo ficaria aberto. RS256: compensa quando outro serviço valida sem emitir.

**Consequências.** Rota inexistente sem token responde 401. Token de outro emissor, audiência ou algoritmo, ou com claims fora do esperado, é recusado; cada caso tem teste.

## ADR-009: Unidade no domínio, integração com PostgreSQL real

**Contexto.** O que mais importa testar depende do PostgreSQL: `UPDATE` condicional, `ON CONFLICT`, constraints e transações.

**Decisão.**

- Domínio em TDD, com testes de unidade sem dependências.
- Integração com `WebApplicationFactory` e PostgreSQL real via Testcontainers, um container para a suíte, e cada teste cria os próprios dados. Os handlers são cobertos pela integração, sem mocks.

**Alternativas descartadas.** Provider em memória e SQLite: não reproduzem o SQL, as transações nem as constraints do PostgreSQL.

**Consequências.** `dotnet test` na solução exige o Docker rodando; os testes de unidade rodam sozinhos.

## ADR-010: Entrega e operação

**Contexto.** Quem clona o repositório precisa subir tudo com um comando e explorar a API sem montar requisições à mão.

**Decisão.**

- .NET 10 (LTS), warnings como erro e versões de pacotes centralizadas.
- Imagem em dois estágios, sem root. O compose sobe banco e API com `service_healthy`, segredos de demonstração e um pool de 50 conexões, metade do limite do banco.
- Health checks, logs JSON com Serilog e OpenAPI com Swagger UI, ligado por configuração.
- CI a cada push: build, testes, subida pelo compose e os testes de concorrência 20 vezes.

**Alternativas descartadas.** Swashbuckle completo: duplicaria o gerador nativo. Retry de conexão na subida: o `service_healthy` resolve a ordem. OpenAPI sempre ligado: exporia a API em qualquer ambiente.

**Consequências.** Na primeira subida, o EF Core registra um erro ao consultar o histórico de migrations antes de ele existir, e o Data Protection, dois avisos. Nada disso afeta o uso.

## O que ficou de fora

- MediatR, AutoMapper e repositório genérico: poucos DTOs, mapeados à mão.
- Retry automático de banco: a concorrência não depende de repetir.
- Eventos de domínio: nenhum consumidor dentro do processo (ver Evolução).
- Provedor de identidade real e refresh token: o enunciado pede JWT simples.
- Rate limiting e cache: sem requisito nem medição que os justifique.
- Limpeza das chaves de idempotência: a tabela é pequena neste volume.
- Ids fortemente tipados e imagem chiseled: ganho pequeno para o tamanho do projeto.

## Evolução

| Item | Onde entraria | Por que não entrou |
| --- | --- | --- |
| Mensageria com outbox transacional | `OrderConfirmed` e `OrderCanceled` gravados na outbox dentro do bloco do `ITransactionRunner` da confirmação e do cancelamento | Nenhum serviço consome eventos |
| Microsserviços | Fronteira entre pedidos e estoque, com uma saga que compensa a baixa | Com um banco, uma transação resolve |
| OpenTelemetry | Traces e métricas no `Program.cs`; o `traceId` dos erros já é o W3C | O log com trace id basta aqui |
| Versionamento de API | Prefixo de rota ou cabeçalho, na primeira quebra de contrato | Um contrato só, sem quebra |
| Teste de carga | Confirmações concorrentes e listagem, no volume do `EXPLAIN ANALYZE` | Correção provada; capacidade não pedida |
| Reserva de estoque na criação | Reservas com expiração, convertidas em baixa na confirmação | O enunciado baixa na confirmação |
