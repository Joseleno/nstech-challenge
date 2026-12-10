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
- O workflow só tem permissão de leitura, o checkout não deixa a credencial gravada, e um push novo cancela a execução anterior da mesma branch.

**Alternativas descartadas.**

- Disparar também em `pull_request`: cada push numa branch com pull request aberto rodaria o CI duas vezes.
- Cache de pacotes NuGet: o cache do `setup-dotnet` exige arquivos de lock (`packages.lock.json`), que o projeto não usa.

**Consequências.** Um push que quebra o build ou um teste aparece em vermelho no GitHub, inclusive no pull request. O CI compila com o mesmo SDK e as mesmas regras de análise da máquina local.
