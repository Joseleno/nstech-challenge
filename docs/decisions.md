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
