# Decisões técnicas

Registro das decisões do projeto no formato ADR. Cada registro traz o contexto, a decisão, as alternativas descartadas e as consequências.

## ADR-001: .NET 10 com o SDK preso à linha 10.0

**Contexto.** O enunciado pede, de preferência, .NET 8 ou superior. O build trata warnings como erro, então uma troca silenciosa de SDK pode mudar o resultado da compilação.

**Decisão.** .NET 10, a versão LTS atual. O `global.json` exige um SDK da linha 10.0 (a partir do 10.0.100, usando o mais novo instalado dessa linha) e recusa versões prévias.

**Alternativas descartadas.**

- .NET 8: também é LTS, mas o suporte terminou em novembro de 2026.
- Sem `global.json`: cada máquina usaria o SDK mais novo instalado, inclusive um 11, com outras regras de análise.

**Consequências.** Uma máquina com um SDK 11 instalado continua compilando com o 10. Quem não tiver nenhum SDK 10 precisa instalar um.

## ADR-002: Quatro projetos, dependências apontando para dentro

**Contexto.** O enunciado pede separar claramente Domain, Application, Infrastructure e API.

**Decisão.** Quatro projetos, cada um referenciando só as camadas mais internas:

| Projeto | Referencia |
| --- | --- |
| `OrderService.Domain` | nada |
| `OrderService.Application` | Domain |
| `OrderService.Infrastructure` | Application e Domain |
| `OrderService.Api` | Application e Infrastructure, esta só para registrar as implementações na injeção de dependência |

**Alternativas descartadas.** Teste de arquitetura com biblioteca (NetArchTest ou similar). As referências entre projetos já impedem a dependência errada na compilação, então o teste repetiria o que o compilador garante.

**Consequências.** Uma referência na direção errada não compila. O Domain e a Application não enxergam o EF Core nem o ASP.NET.

## ADR-003: Build rigoroso e versões centralizadas

**Contexto.** O repositório precisa compilar do mesmo jeito na máquina de quem o clona, dias ou semanas depois da entrega, e avisos ignorados viram dívida.

**Decisão.**

- `Directory.Build.props` vale para todos os projetos: nullable ligado, warnings tratados como erro e os analisadores do SDK no nível `10.0-recommended`. O build também verifica a regra de namespace com escopo de arquivo do `.editorconfig` (IDE0161).
- Exceção aos warnings como erro: os alertas de pacote com vulnerabilidade conhecida (NU1901 a NU1904) continuam como aviso.
- `Directory.Packages.props` centraliza as versões dos pacotes (Central Package Management). Nenhum projeto declara versão.

**Alternativas descartadas.**

- Nível de análise `latest`: acompanha o SDK instalado, e um SDK mais novo poderia trazer regras novas e quebrar o build sem nenhuma mudança no código.
- Alertas de vulnerabilidade como erro: no .NET 10 a auditoria cobre também as dependências transitivas, e um alerta publicado depois da entrega quebraria o build de quem clona o repositório.
- Versão declarada em cada `.csproj`: dois projetos poderiam usar versões diferentes do mesmo pacote.

**Consequências.** Qualquer aviso do compilador ou dos analisadores impede o build. O alerta de vulnerabilidade continua aparecendo na saída do build, sem interrompê-lo. Uma regra que conflite com uma convenção do projeto é desligada só onde conflita, com o motivo registrado (como a CA1707 no ADR-004).

## ADR-004: xUnit v3 com VSTest e Shouldly

**Contexto.** Os testes precisam rodar com `dotnet test`, sem configuração extra, no terminal, no CI e em qualquer IDE.

**Decisão.**

- xUnit v3, a linha atual do xUnit, pelo pacote `xunit.v3.mtp-off`, que mantém o executor VSTest, padrão do `dotnet test` no SDK 10.
- Asserções com Shouldly.
- Nomes de teste no padrão `Método_Cenário_ResultadoEsperado`. Por isso a regra CA1707, que proíbe sublinhado em identificadores, fica desligada nos projetos de teste.

**Alternativas descartadas.**

- Microsoft Testing Platform: fica como evolução. O VSTest funciona sem configuração extra.
- FluentAssertions: passou a ter licença comercial a partir da versão 8, e o Shouldly cobre o mesmo uso.

**Consequências.** `dotnet test` na raiz encontra e roda todos os testes da solução.

## ADR-005: PostgreSQL com EF Core, nomes em snake_case e pool de contextos

**Contexto.** O enunciado pede EF Core com migrations e PostgreSQL. O EF Core gera nomes de tabela e coluna em PascalCase, e no PostgreSQL esses nomes exigem aspas em todo SQL escrito à mão, como os `UPDATE` condicionais de status e de estoque.

**Decisão.**

- Provider Npgsql com `EFCore.NamingConventions`, que gera os nomes em snake_case (`order_items`, `available_quantity`).
- Contextos registrados com `AddDbContextPool`, que reaproveita as instâncias entre requisições.
- A connection string `OrderService` é obrigatória: sem ela, a API não sobe e informa o motivo.

**Alternativas descartadas.**

- Nomes padrão do EF Core: obrigariam aspas em todo SQL escrito à mão.
- Nome de cada tabela e coluna configurado à mão: repetitivo, e fácil de esquecer numa coluna nova.
- `AddDbContext` sem pool: cria e descarta um contexto a cada requisição. O pool evita esse custo, e reaproveitar é seguro porque o contexto deste projeto não guarda estado da requisição.

**Consequências.** SQL escrito à mão usa os nomes do banco, sem aspas. Um contexto do pool não pode guardar estado da requisição, como o usuário atual.

## ADR-006: Health checks de vida e de prontidão separados

**Contexto.** Quem opera a API precisa saber duas coisas diferentes: se o processo está de pé e se ele consegue atender. As respostas pedem reações diferentes. Processo parado se reinicia; banco fora do ar não se resolve reiniciando a API.

**Decisão.**

- `/health/live` responde 200 sem executar nenhuma verificação.
- `/health/ready` executa todas as verificações registradas (hoje, a conexão com o banco) e responde 503 se alguma falhar.

**Alternativas descartadas.** Um endpoint único que consulta o banco: uma oscilação do banco faria um orquestrador reiniciar a API sem motivo.

**Consequências.** Uma verificação nova entra na prontidão sem mudança nos endpoints. Os testes de integração cobrem os dois endpoints com o banco disponível e com o banco inacessível.

## ADR-007: Testes de integração contra PostgreSQL real

**Contexto.** O que mais importa testar neste projeto depende do comportamento do PostgreSQL: `UPDATE` condicional sob concorrência, `ON CONFLICT`, constraints e transações.

**Decisão.**

- `WebApplicationFactory` sobe a API inteira, com um PostgreSQL de verdade em container (Testcontainers, imagem `postgres:17-alpine`).
- Um único container para a suíte, compartilhado por uma fixture de coleção do xUnit.
- A API de teste roda no ambiente `Testing`, para não carregar o `appsettings.Development.json`, que aponta para o banco local. A connection string do container é injetada pela fixture.
- Cada teste cria os próprios dados, com Ids novos. Ninguém limpa o banco entre testes.

**Alternativas descartadas.**

- Provider em memória do EF Core e SQLite: não reproduzem o SQL, as transações nem as constraints do PostgreSQL, justamente o que precisa ser testado.
- Um container por classe de teste: cada um leva segundos para subir.
- Fixture de assembly do xUnit v3, que deixaria as classes rodarem em paralelo: o ganho de tempo é pequeno numa suíte deste tamanho, e os testes de concorrência passariam a disputar o banco com as outras classes.

**Consequências.** `dotnet test` na solução exige o Docker rodando. As classes de integração rodam em série; os testes de concorrência disparam as requisições em paralelo dentro do próprio teste. Como os dados são exclusivos de cada teste, a ordem de execução não importa.

## ADR-008: CI no GitHub Actions a cada push

**Contexto.** Toda mudança entra na `main` por pull request, e o pull request só é mergeado com o build e os testes passando. Os testes de integração precisam de Docker (ADR-007).

**Decisão.**

- Um workflow no GitHub Actions, disparado por push em qualquer branch. O pull request mostra o resultado do último commit da branch.
- Runner Ubuntu, que já vem com Docker para o Testcontainers.
- SDK instalado pelo `actions/setup-dotnet` a partir do `global.json`, com a mesma regra da máquina local (ADR-001).
- Restore, build e testes em Release, com os mesmos avisos tratados como erro do build local.
- O workflow só tem permissão de leitura, o checkout não deixa a credencial gravada, e um push novo cancela a execução anterior da mesma branch, menos na `main`, onde cada merge mantém a sua.
- Um segundo job sobe o `docker compose`, espera o `/health/ready`, pede um token e lista os produtos com ele (ADR-015).

**Alternativas descartadas.**

- Disparar também em `pull_request`: cada push numa branch com pull request aberto rodaria o CI duas vezes.
- Cache de pacotes NuGet: o cache do `setup-dotnet` exige arquivos de lock (`packages.lock.json`), que o projeto não usa.

**Consequências.** Um push que quebra o build, um teste ou a subida pelo compose aparece em vermelho no GitHub, inclusive no pull request. O CI compila com o mesmo SDK e as mesmas regras de análise da máquina local.

## ADR-009: Value objects de moeda e dinheiro, com exceção para valor inválido

**Contexto.** Pedido e produto precisam de moeda e de valor monetário com regras próprias. O projeto usa `Result` para erros esperados, como as regras de negócio do pedido. Já os valores de moeda e de produto chegam ao domínio validados: a moeda do request é conferida na borda, e produtos só são criados pelo seed e pelos testes.

**Decisão.**

- `Currency`: código ISO 4217 com exatamente três letras maiúsculas, conferido na criação.
- `Money`: valor (`decimal`) não negativo e moeda obrigatória.
- Os dois são records imutáveis, com construção validada e comparação por valor.
- `Product.Create` recusa Id vazio, nome em branco, preço ausente e estoque negativo.
- Valor inválido nesses tipos lança exceção (`ArgumentException`), não `Result`: indica erro de programação, não regra de negócio.

**Alternativas descartadas.**

- `Result` também nos value objects: obrigaria cada chamador a tratar um erro que o fluxo já impede, e criaria códigos de erro que nenhum cliente da API receberia.
- `record struct`: o valor padrão (`default`) criaria uma moeda sem código, sem passar pela validação.
- Aceitar a moeda em minúsculas e converter: esconderia um erro de quem chama. O código precisa chegar como o ISO 4217 define.

**Consequências.** Uma `Currency` ou um `Money` que existe é sempre válido, e ninguém precisa revalidá-lo. Uma exceção vinda desses tipos aponta um bug. O `Result` entra com o pedido, para as regras de negócio.

## ADR-010: Produto mapeado com o preço como tipo complexo do EF Core

**Contexto.** O `Product` expõe o preço como `Money`, e a tabela `products` guarda o valor em `unit_price numeric(18,2)` e a moeda em `currency char(3)`. O domínio não referencia o EF Core (ADR-002).

**Decisão.**

- O `Money` é mapeado como tipo complexo (`ComplexProperty`): `Amount` vai para `unit_price`, e `Currency` vai para `currency`, convertida de e para o código ISO.
- As propriedades do `Product` continuam só de leitura. O mapeamento as declara explicitamente, e o EF grava nos campos por trás delas.
- Um construtor privado sem parâmetros existe só para o EF, que não consegue passar um tipo complexo pelo construtor.
- A tabela tem `CHECK (available_quantity >= 0)`, segunda barreira depois da regra do domínio.

**Alternativas descartadas.**

- Guardar valor e moeda em campos separados no `Product` e montar o `Money` numa propriedade calculada: duplica o estado e obriga as consultas a usar os campos internos.
- Owned type (`OwnsOne`): é um tipo de entidade com chave escondida. O tipo complexo foi criado no EF Core 8 justamente para value objects, que não têm identidade.

**Consequências.** O construtor privado é a única concessão do domínio ao EF. Consultas podem filtrar e projetar pelo preço (`p.UnitPrice.Amount`), traduzido para a coluna.

## ADR-011: Migrations e produtos de exemplo no startup, por configuração

**Contexto.** O enunciado pede migrations aplicadas automaticamente. Produtos de exemplo ajudam a demonstrar a API, mas não podem ir para um ambiente que não os quer.

**Decisão.**

- Um hosted service roda antes de a API aceitar requisições. Ele aplica as migrations se `Database:MigrateOnStartup` estiver ligado e insere os produtos de exemplo se `Database:SeedDemoData` estiver ligado. Os dois ficam desligados por padrão e ligados em Development.
- Os produtos de exemplo ficam fora das migrations, com Ids fixos e todos em BRL. O seed usa `INSERT ... ON CONFLICT (id) DO NOTHING`: um reinício não desfaz o estoque alterado por pedidos, e várias instâncias subindo juntas não duplicam nem derrubam umas às outras.
- Se a migration falhar, a API não sobe e o log mostra o motivo.

**Alternativas descartadas.**

- `UseSeeding` e `UseAsyncSeeding` do EF Core: rodam em toda inicialização do banco feita pelo EF (`Migrate`, `EnsureCreated`, `dotnet ef database update`), exigem a mesma lógica em versão síncrona e assíncrona e acoplariam o seed à aplicação das migrations, enquanto aqui o seed tem a própria configuração.
- Ler os Ids existentes e inserir os que faltam: duas instâncias subindo juntas leem a mesma lista e a segunda falha com chave duplicada. O lock de migrations do EF não cobre o seed.
- `HasData`: os dados entrariam nas migrations e iriam para qualquer ambiente que as aplicasse.
- Migrations só por `dotnet ef database update` ou por bundle: dão mais controle num deploy real, mas o enunciado pede migrations automáticas.

**Consequências.** Rodar a API localmente exige o banco no ar antes. Os testes de integração ligam as migrations e deixam o seed desligado: nenhum teste depende dos produtos de exemplo. Os testes do seed usam um banco próprio no mesmo container, inclusive com quatro instâncias subindo ao mesmo tempo. A pasta de migrations é marcada como código gerado no `.editorconfig`, fora da análise de estilo.

## ADR-012: Erros em ProblemDetails e logs estruturados com Serilog

**Contexto.** Quem consome a API precisa de um formato único de erro, inclusive para os erros que nascem fora dos controllers (rota inexistente, falta de token, exceção inesperada). Quando um cliente relata um erro, precisa ser possível achar a requisição no log.

**Decisão.**

- Todo erro sai como `ProblemDetails` (RFC 9457). `AddProblemDetails` e `UseStatusCodePages` cobrem os status gerados fora dos controllers. Um `IExceptionHandler` global registra a exceção no log e responde 500, sem stack trace e sem a mensagem interna.
- O `traceId` do `ProblemDetails` é o trace id W3C (32 caracteres hexadecimais), o mesmo valor do campo `@tr` do log. O padrão do ASP.NET Core devolve o `traceparent` inteiro (`00-<trace>-<span>-00`), que não aparece assim no log.
- Serilog configurado só no `Program.cs`, com saída JSON compacta no console e uma linha por requisição, com método, caminho, status, duração e trace id. O resto do código usa `ILogger<T>` com `[LoggerMessage]`. Os níveis mínimos ficam na seção `Serilog` do `appsettings.json`.
- `Serilog.AspNetCore` 10.0.0. A versão 11 traria os pacotes `Microsoft.Extensions.*` da versão 11 para uma aplicação .NET 10.

**Alternativas descartadas.**

- Deixar o log da exceção com o middleware: a partir do .NET 10, ele não registra a exceção que um `IExceptionHandler` tratou. Sem o log no próprio handler, o 500 não deixaria rastro, e um teste cobre isso.
- Middleware próprio com `try/catch`: repetiria o que o `UseExceptionHandler` já faz, inclusive escolher o formato da resposta pelo `Accept`.
- `AddJsonConsole` e `UseHttpLogging` do próprio ASP.NET Core: atendem o essencial, mas pedem configuração dos campos e da combinação das linhas. O Serilog, já previsto na stack, entrega a linha por requisição e a saída estruturada com menos configuração.
- Manter o `traceparent` completo no `ProblemDetails`: quem investiga teria que extrair o trace id antes de buscar no log.

**Consequências.** O `traceId` que o cliente recebe é achado direto no log, junto com a linha da requisição e a da exceção, quando houver. Um cliente que não aceita JSON (`Accept: text/html`) recebe os erros sem corpo como texto simples. Os testes de integração leem os logs por um sink registrado no contêiner de injeção de dependência e acionam a falha por um endpoint que só existe no teste.

## ADR-013: Result com erro tipado e uma tabela única de erro para status HTTP

**Contexto.** O enunciado separa erro de formato, regra de negócio, conflito, recurso não encontrado e falta de permissão, cada um com o seu status. Erro esperado não deve virar exceção. O login trouxe o primeiro caso: usuário ou senha inválidos.

**Decisão.**

- `Result` e `Result<T>` no domínio, com um `Error` que tem código, mensagem e tipo. Erro esperado volta como `Result`; exceção fica para o inesperado.
- Tipos de erro: regra (422), conflito (409), não encontrado (404), sem permissão (403) e não autenticado (401). A tradução para status HTTP fica num único lugar da Api, que responde `ProblemDetails` com o `code` do erro.
- As fábricas ficam na classe não genérica (`Result.Success(valor)`, `Result.Failure<T>(erro)`), o que atende a regra CA1000 sem desligá-la. Sucesso sem valor (`null`) e falha sem erro são recusados na criação. A CA1716 foi desligada: ela reclama do nome `Error` por ser palavra reservada do Visual Basic, e a solução é só C#.
- Erro de formato (400) continua com DataAnnotations e o `[ApiController]`, sem passar pelo `Result`.

**Alternativas descartadas.**

- Exceções de negócio traduzidas por um filtro: o fluxo de negócio passaria por exceção, mais caro e invisível na assinatura do método.
- Biblioteca de `Result`: uma dependência para algo que cabe em três tipos pequenos.
- `null` no login: resolveria o caso, mas criaria um segundo jeito de sinalizar falha, antes de o pedido chegar.
- Renomear `Error` para `DomainError`: só para atender uma regra que protege chamadores em Visual Basic.

**Consequências.** A assinatura do handler mostra que ele pode falhar, e o controller só traduz o resultado. Os erros do pedido entram sem mexer na tradução.

## ADR-014: Autenticação JWT com usuários de demonstração e token exigido por padrão

**Contexto.** O enunciado pede autenticação e autorização básicas com JWT. Não há provedor de identidade.

**Decisão.**

- `POST /auth/token` troca usuário e senha por um JWT HS256 com `sub`, `role`, `iss` e `aud`, válido por 60 minutos. Três usuários de demonstração na configuração, dois clientes com `customerId` fixo e um admin, fazem o papel do provedor de identidade. A senha é comparada em tempo constante, sobre hashes SHA-256 de tamanho fixo, e a comparação acontece mesmo quando o usuário não existe: nem o tempo de resposta nem o tamanho da senha revelam se um usuário existe.
- Toda rota exige token por padrão (política de fallback). `/auth/token` e os health checks são marcados como anônimos, e uma rota nova já nasce protegida.
- `UseAuthentication` e `UseAuthorization` são chamados explicitamente depois do tratamento de erros. Sem isso, o ASP.NET Core os coloca logo após o roteamento, e o 401 sairia sem `ProblemDetails` e sem linha no log de requisição. Um teste cobre isso.
- A chave de assinatura, com pelo menos 32 bytes, fica fora do `appsettings.json`: Development tem um valor próprio, o compose recebe por variável e os testes definem a sua. Sem issuer, audience ou chave válida, a API não sobe.
- A emissão do token fica na Api, junto da validação, com chave, issuer e audience num só lugar. A Application define só as portas (`IUserDirectory` e `ITokenIssuer`) e o handler do login.
- `MapInboundClaims = false`, com `sub` e `role` lidos sem renomeação, e só HS256 aceito na validação.
- Tolerância de relógio de 30 segundos, no lugar dos 5 minutos padrão: a API valida só os tokens que ela emite, e um token vencido deixa de valer quase na hora.
- O JwtBearer 10.0.16 traz o `Microsoft.Bcl.Cryptography` 10.0.2, afetado pela CVE-2026-128145 (negação de serviço). A versão corrigida, 10.0.16, é fixada por transitive pinning no `Directory.Packages.props`, até o `Microsoft.IdentityModel` passar a trazê-la.

**Alternativas descartadas.**

- `[Authorize]` em cada controller: um controller novo sem o atributo ficaria aberto.
- Provedor de identidade real e refresh token: o enunciado pede JWT simples.
- Emissão do token na Infrastructure: o projeto precisaria do pacote de JWT só para isso, e a chave ficaria em dois lugares.
- RS256 com par de chaves: compensa quando outro serviço valida o token sem poder emitir; aqui a mesma API emite e valida.
- Referência direta ao pacote corrigido no csproj: pareceria uma dependência usada pelo código.

**Consequências.** Uma rota inexistente chamada sem token responde 401, e não 404, porque a autorização roda antes de se saber que a rota não existe; com token, responde 404. Os testes emitem tokens por um helper com a chave de teste, e só os testes do `/auth/token` passam pelo endpoint, inclusive um que usa o token emitido numa rota protegida. Tokens de outro issuer, de outra audiência, com outro algoritmo ou sem assinatura são recusados, cada caso com o seu teste.

## ADR-015: Docker e compose para subir tudo com um comando

**Contexto.** Quem clona o repositório precisa subir a API e o banco sem passo manual e sem criar arquivo. A API também precisa rodar fora do Docker, com o banco no container.

**Decisão.**

- `Dockerfile` em dois estágios: o SDK do .NET 10 compila e publica; a imagem final é a `aspnet:10.0`, roda com o usuário sem root que ela já traz (`app`, UID 1654) e escuta na porta 8080, a padrão da imagem. O restore vem antes da cópia do código, para a camada ser reaproveitada enquanto as dependências não mudam.
- `.dockerignore` como lista de permissão: o contexto do build recebe só o que o build usa. O `appsettings.Development.json` fica de fora, e a chave de desenvolvimento não entra na imagem.
- `docker-compose.yml`: o `db` usa `postgres:17-alpine` com volume nomeado; a `api` sobe depois de o banco ficar saudável (`depends_on` com `service_healthy`), em Production, com a configuração por variáveis de ambiente: connection string, migrations e produtos de exemplo ligados e a chave JWT com valor padrão de demonstração, que `JWT_KEY` sobrescreve. Nenhum `.env` é obrigatório. As portas do banco e da API são publicadas só em `127.0.0.1`, porque a senha do banco e a chave padrão estão no repositório.
- O healthcheck do banco usa TCP (`pg_isready -h 127.0.0.1`). Ao criar um banco novo, a imagem do PostgreSQL roda um servidor temporário só no socket local; a checagem pelo socket diria que o banco está pronto antes da hora, e a API cairia ao aplicar a migration nesse intervalo.
- Sem healthcheck no container da API: a imagem `aspnet` não tem `curl`, e instalar um cliente HTTP só para isso aumenta a imagem e a superfície de ataque. Um orquestrador usaria o `/health/live` (ADR-006).
- `GSS Encryption Mode=Disable` na connection string: o Npgsql 10 tenta criptografia GSS por padrão, e a imagem não tem a biblioteca do Kerberos. O Npgsql segue sem GSS, mas cada subida escreveria um erro fora do formato JSON.
- O perfil local do `launchSettings.json` usa a mesma porta 8080 e não abre o navegador, para o mesmo arquivo `.http` servir ao compose e ao `dotnet run`.
- Um segundo job do CI sobe o compose, chama o `/health/ready`, pede um token e confere que `GET /products` traz um produto de exemplo, o que prova as migrations e o seed. Roda a cada push.

**Alternativas descartadas.**

- Container em Development: carregaria a chave de desenvolvimento e esconderia diferenças de Production.
- `.env` com os segredos: um arquivo a mais para criar antes da primeira execução.
- Retry de conexão na subida da API: o `service_healthy` resolve a ordem sem código.
- Imagem chiseled: menor e sem shell, mas fica fora do escopo.

**Consequências.** `docker compose up` sobe tudo, e `docker compose down -v` apaga os dados. Na primeira subida aparecem um erro do EF Core (a consulta ao histórico de migrations antes de a tabela existir) e dois avisos do Data Protection (chaves guardadas dentro do container, sem criptografia). O Data Protection é registrado pela autenticação e protege cookies, tokens CSRF e TempData, que a API não usa, porque o JWT é validado pela assinatura. As três mensagens são inofensivas e continuam visíveis: nenhuma categoria de log foi silenciada. Os valores do compose servem só para demonstração.

## ADR-016: Agregado do pedido com as regras de criação e as transições de status

**Contexto.** O enunciado define as regras de criação do pedido (itens, quantidades, produtos, moeda, total) e uma máquina de estados com confirmação e cancelamento. Repetir uma operação já feita não pode falhar nem mudar nada.

**Decisão.**

- `Order` é a raiz do agregado, com construtor privado. A criação passa só por `Order.Place`, que devolve `Result<Order>` e aplica, nesta ordem: pelo menos um item, quantidade maior que zero em cada linha, itens repetidos do mesmo produto consolidados, todo produto existe, moeda do produto igual à do pedido, quantidade consolidada dentro do estoque lido naquele momento. A checagem de estoque é antecipada: nada fica reservado, e o estoque só baixa na confirmação.
- O `Place` recebe os produtos já lidos e decide tudo sem acessar o banco.
- O Id do pedido (Guid v7) chega pronto ao `Place`, porque a idempotência vai precisar dele antes de o pedido existir. O `CreatedAt` sai em UTC e truncado para microssegundos, a precisão do PostgreSQL, para a resposta da criação ser igual à leitura.
- O pedido nasce `Placed`. `Draft` fica na enumeração porque o enunciado o lista, mas não existe passo de rascunho.
- `Confirm()` e `Cancel()` aplicam a máquina de estados e devolvem a transição (de onde, para onde). Repetir a operação devolve a transição sem mudança; confirmar um pedido cancelado devolve `Order.InvalidTransition`. A gravação vai usar essa transição num `UPDATE` condicional (`WHERE status = <de onde>`), porque só o banco protege contra duas requisições simultâneas.
- O item não tem moeda própria: preço e total da linha são decimais na moeda do pedido. O total do pedido é um `Money`, gravado para a listagem não somar itens. `Money.Add` lança exceção para moedas diferentes, caso que o `Place` já recusou antes com `Order.CurrencyMismatch`.
- Nenhum arredondamento: o pedido recebe só produto e quantidade, nunca preço, e o preço vem do produto com duas casas.

**Alternativas descartadas.**

- Pedido nascendo `Draft` e passando a `Placed`: um estado e uma chamada a mais sem nenhuma regra própria.
- Reservar estoque na criação: pedido abandonado prenderia estoque, e a liberação exigiria expiração.
- `Money` também no item, calculado pela moeda do pedido: o item precisaria de uma navegação de volta para o pedido só para isso.
- Regras de produto e estoque no handler: ficariam fora dos testes de unidade e espalhariam a regra entre camadas.

**Consequências.** Toda regra de criação e de transição tem teste de unidade, sem banco. O código e o tipo de cada erro também são testados, porque definem o status HTTP e o `code` do `ProblemDetails`.

## ADR-017: Persistência do pedido, separação de comandos e consultas e uma única fronteira de transação

**Contexto.** A Application não pode referenciar o EF Core. As mudanças de status e de estoque vão ser `UPDATE` condicionais, que executam na hora, fora do rastreamento de mudanças, e precisam de uma transação explícita em volta. As leituras de tela não precisam do agregado.

**Decisão.**

- Separação de comandos e consultas (CQRS leve, sem mediator). Os comandos vão passar pelo agregado: `IOrderRepository` só carrega o pedido com os itens e adiciona pedido novo. Consultas passam por `IOrderQueries`, com projeção direta para DTO e sem tracking, e nunca carregam o agregado. É o mesmo banco e o mesmo `DbContext`.
- O repositório também carrega sem tracking: o status muda em memória, mas quem grava é o `UPDATE` condicional. Com tracking, o `SaveChanges` também gravaria o status, num `UPDATE` sem condição, e duas requisições simultâneas passariam as duas.
- `ITransactionRunner` é a única fronteira de transação: abre a transação, executa o trabalho e, se ele der certo, chama `SaveChangesAsync` e faz commit. O trabalho devolve `Result`. Sem commit, seja por falha, seja por exceção no trabalho ou no `SaveChangesAsync`, a transação desfaz o banco e o change tracker é limpo, para nada do que falhou ser gravado depois no mesmo escopo. Handlers e repositórios não chamam `SaveChangesAsync`.
- `IOrderQueries.GetByIdAsync` recebe o `customerId` que restringe a busca, ou nulo para o admin. Pedido de outro cliente volta como não encontrado.
- `orders` guarda o total e a moeda como tipo complexo do `Money`, como o preço do produto, e o status como texto, com `CHECK` dos valores da enumeração.
- `order_items` é mapeada como entidade própria do pedido (`OwnsMany`): o item só existe dentro dele e sempre vem junto. A chave é `(order_id, product_id)`, com `CHECK (quantity > 0)`, cascade a partir do pedido e restrict a partir do produto, que não pode ser apagado com pedidos.
- Os produtos de um pedido são lidos numa única consulta (`WHERE id = ANY(@ids)`), e o pedido por Id, com os itens, também numa só. O total da linha é calculado no DTO, porque no SQL `numeric(18,2)` vezes `numeric(18,2)` sai com quatro casas.
- Os índices da listagem, `(customer_id, created_at DESC, id DESC)` e `(created_at DESC, id DESC)`, nascem com a tabela, na ordem da paginação.

**Alternativas descartadas.**

- `IUnitOfWork` com `Commit()` ou repositório genérico: o `DbContext` já é a unidade de trabalho.
- Item como entidade comum, com conjunto próprio no `DbContext`: permitiria ler e alterar item fora do pedido.
- Responder às leituras carregando o agregado: materializa entidades e mistura o modelo de escrita com o de leitura.
- Índice por `status`: só entra se o plano de execução da listagem mostrar ganho.

**Consequências.** A Application conhece só as portas. Testes de integração provam que o runner desfaz um `UPDATE` já executado quando o trabalho falha, quando lança exceção e quando o `SaveChanges` falha; que nada disso é gravado por uma chamada seguinte; que um pedido alterado em memória não é gravado; e que o banco recusa status desconhecido, quantidade zero e produto inexistente e cria os índices na ordem da paginação.

## ADR-018: API de pedidos com formato na borda, regra no domínio e autorização no handler

**Contexto.** `POST /orders` e `GET /orders/{id}` precisam separar erro de formato (400), regra de negócio (422), falta de permissão (403) e pedido inexistente (404). Um cliente só cria e vê os próprios pedidos; o admin pode tudo.

**Decisão.**

- O controller só traduz: monta o comando com o `Requester` (Id e papel lidos do token), chama o handler e converte o `Result` pela tabela única de status.
- Formato na borda, com DataAnnotations: Ids obrigatórios e diferentes de `Guid.Empty`, moeda com três letras maiúsculas, quantidade de 1 a 10.000, no máximo 100 itens e nenhum item nulo. A lista vazia passa pela borda e o domínio a recusa com 422 `Order.EmptyItems`, porque "pelo menos um item" é regra de negócio.
- A autorização fica no handler, decidida pelo `Requester`, o único ponto que diz por quais clientes alguém pode agir. Cliente criando pedido para outro `customerId` recebe 403 `Auth.Forbidden`. Pedido de outro cliente responde 404 `Order.NotFound`, igual a um Id inexistente, para não revelar quais Ids existem.
- A criação roda no `ITransactionRunner`: lê os produtos numa consulta, gera o Id v7, chama `Order.Place` com a hora do `TimeProvider` e adiciona o pedido. Depois do commit, o corpo do 201 é lido pela mesma consulta do `GET`, para o qual o `Location` aponta, e as duas respostas saem idênticas.
- O JSON traz enums em texto, valores com duas casas e datas em UTC.
- `GET /products`, só leitura, segue o caminho das consultas: projeção direta para DTO, sem tracking, ordenada por nome. Traz a moeda ao lado do preço, porque um pedido em outra moeda responde 422.

**Alternativas descartadas.**

- Autorização por atributo ou política na API: a regra depende do `customerId` do payload e do dono do pedido; no handler ela fica junto do caso de uso.
- 403 para pedido de outro cliente: confirmaria que o Id existe.
- Montar a resposta da criação a partir do agregado em memória: um segundo mapeamento, que poderia divergir do `GET`.
- `[MinLength(1)]` nos itens: transformaria uma regra do domínio em erro de formato.

**Consequências.** Testes de integração cobrem cada 400 pelo campo, cada 422 pelo código, o 403, o 404 de pedido alheio, o admin agindo por qualquer cliente, o formato do JSON, a resposta da criação igual à do `GET` e a listagem de produtos. O arquivo `OrderService.Api.http` percorre esses casos com os Ids fixos dos usuários e dos produtos de exemplo.
