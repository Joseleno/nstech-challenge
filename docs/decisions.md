# Decisões técnicas

Registro curto das escolhas do projeto. Cada decisão traz o motivo e, quando houver, a alternativa descartada.

## Runtime: .NET 10

O .NET 10 é a versão LTS atual, e o enunciado aceita .NET 8 ou superior. O `global.json` exige um SDK da linha 10.0 (a partir do 10.0.100, usando o mais novo instalado dessa linha) e recusa versões prévias. Uma máquina com um SDK 11 instalado continua compilando com o 10.

## Camadas: quatro projetos, dependências apontando para dentro

| Projeto | Referencia |
| --- | --- |
| `OrderService.Domain` | nada |
| `OrderService.Application` | Domain |
| `OrderService.Infrastructure` | Application e Domain |
| `OrderService.Api` | Application e Infrastructure, esta só para registrar as implementações na injeção de dependência |

Descartado: teste de arquitetura com biblioteca (NetArchTest ou similar). As referências entre projetos já impedem a dependência errada na compilação, então o teste repetiria o que o compilador garante.

## Configuração comum de build

- `Directory.Build.props` vale para todos os projetos: nullable ligado, warnings tratados como erro e os analisadores do SDK no nível recomendado da versão 10 (`10.0-recommended`). O nível é fixo, e não `latest`, para que um SDK mais novo não traga regras novas e quebre o build sem nenhuma mudança no código.
- O build também verifica a regra de namespace com escopo de arquivo definida no `.editorconfig` (IDE0161).
- Exceção aos warnings como erro: os alertas de pacote com vulnerabilidade conhecida (NU1901 a NU1904) continuam como aviso. No .NET 10 a auditoria cobre também as dependências transitivas, e um alerta publicado depois da entrega quebraria o build de quem clona o repositório sem nenhuma mudança no código. O alerta continua aparecendo na saída do build.
- `Directory.Packages.props` centraliza as versões dos pacotes (Central Package Management). Nenhum projeto declara versão, então dois projetos não têm como usar versões diferentes do mesmo pacote.

## Testes: xUnit v3 e Shouldly

- xUnit v3 é a linha atual do xUnit. O projeto usa o pacote `xunit.v3.mtp-off`, que mantém o executor VSTest, padrão do `dotnet test` no SDK 10: o comando funciona sem configuração extra e qualquer IDE encontra os testes. A Microsoft Testing Platform fica como evolução.
- Asserções com Shouldly. Descartado: FluentAssertions, que passou a ter licença comercial a partir da versão 8; o Shouldly cobre o mesmo uso.
- Nos projetos de teste, a regra CA1707 fica desligada, porque os nomes seguem o padrão `Método_Cenário_ResultadoEsperado`.
