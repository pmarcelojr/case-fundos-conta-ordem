# API de Fundos Conta e Ordem (simulada)

Case público de portfólio de **Marcelo Santos** — backend .NET e Python, APIs e AWS.

> **Aviso de simulação:** este projeto é 100% simulado, com dados fictícios
> (fundos, cotistas, documentos e valores inventados). Não usa, não reproduz
> e não tem relação com sistemas, dados ou regras internas de nenhum
> empregador ou instituição financeira real.

## O problema

Em fundos **conta e ordem**, um distribuidor aplica e resgata em fundos de
terceiros em nome dos seus clientes. Nesse fluxo, o erro mais caro não é a
requisição falhar — é ela **ser processada duas vezes**: um retry de rede,
um timeout ou um clique duplo não pode virar dois aportes.

Este case constrói a fatia central desse sistema e prova, com código e
testes, a regra de ouro do backend financeiro: **idempotência**. Repetir a
mesma requisição com a mesma chave devolve o mesmo resultado, sem duplicar
a movimentação.

## Arquitetura (Fase 1 — MVP)

```mermaid
flowchart LR
    Cliente["Cliente<br/>(distribuidor simulado)"] -->|"HTTP + Idempotency-Key"| API["API .NET 8<br/>Minimal APIs"]
    API --> Servico["FundosService<br/>regras de negócio"]
    Servico --> RepoF["IFundoRepositorio"]
    Servico --> RepoC["ICotistaRepositorio"]
    Servico --> RepoM["IMovimentacaoRepositorio"]
    Servico --> RepoI["IIdempotenciaRepositorio"]
    RepoF --> Memoria["Implementação<br/>em memória (Fase 1)"]
    RepoC --> Memoria
    RepoM --> Memoria
    RepoI --> Memoria
    Memoria -.->|"próxima fatia"| Postgres["PostgreSQL<br/>+ EF Core"]
```

- **Domínio:** `Fundo`, `Cotista`, `Movimentacao` (aporte/resgate) e
  `Posicao` consolidada a partir das movimentações.
- **Aplicação:** `FundosService` concentra as regras — valor positivo,
  fundo/cotista existentes, saldo suficiente no resgate e idempotência.
- **Persistência atrás de interfaces:** nesta fatia, repositórios em
  memória. A próxima fatia troca a implementação por PostgreSQL com
  EF Core sem tocar no serviço nem nos endpoints. Isso ainda **não**
  existe — está no roadmap, não fingido no código.

## Como rodar

Pré-requisito: SDK do .NET 8.

```bash
dotnet run --project src/FundosContaOrdem.Api
```

A API sobe em `http://localhost:5000` (ou na porta indicada no terminal).
`GET /` lista os endpoints.

Testes:

```bash
dotnet test
```

## Endpoints

| Método | Rota | Descrição |
| --- | --- | --- |
| `POST` | `/fundos` | Cadastra um fundo fictício |
| `GET` | `/fundos` | Lista os fundos |
| `POST` | `/cotistas` | Cadastra um cotista fictício |
| `POST` | `/aportes` | Aporta (compra cotas). Exige header `Idempotency-Key` |
| `POST` | `/resgates` | Resgata (vende cotas). Exige header `Idempotency-Key` |
| `GET` | `/cotistas/{cotistaId}/posicao/{fundoId}` | Posição do cotista no fundo |

Exemplo de aporte:

```bash
curl -X POST http://localhost:5000/aportes \
  -H "Content-Type: application/json" \
  -H "Idempotency-Key: aporte-2026-0001" \
  -d '{"fundoId":"<id-do-fundo>","cotistaId":"<id-do-cotista>","valor":1000.00}'
```

Repetir o mesmo comando devolve a **mesma movimentação** com
`"repetida": true` e status `200`, sem duplicar o aporte. Usar a mesma
chave com dados diferentes retorna `409 Conflict`.

Erros de negócio retornam `ProblemDetails` com um campo `codigo`
(`valor_invalido`, `saldo_insuficiente`, `fundo_nao_encontrado`,
`cotista_nao_encontrado`, `idempotencia_obrigatoria`,
`idempotencia_conflito`).

## Decisões e trade-offs

- **Minimal APIs em vez de controllers:** a superfície é pequena e
  orientada a recursos; Minimal APIs deixam os endpoints legíveis num
  arquivo só e reduzem cerimônia. Se a API crescer (filtros, versionamento,
  muitos recursos), controllers ou módulos por recurso passam a valer.
- **Idempotência no serviço, não no endpoint:** a regra vale para qualquer
  entrada futura (fila, gRPC, job), não só HTTP. Detalhes em
  [`docs/adr/0001-idempotencia.md`](docs/adr/0001-idempotencia.md).
- **Posição calculada das movimentações:** a movimentação é a fonte da
  verdade (imutável); a posição é derivada. Evita saldo dessincronizado,
  ao custo de somar o histórico — aceitável nesta escala e fácil de
  otimizar depois com projeção/materialização.
- **`decimal` para dinheiro e cotas:** nunca `double` em valor financeiro.
- **Repositório em memória nesta fatia:** o objetivo da Fase 1 é provar a
  regra de negócio com testes; banco entra na fatia seguinte atrás das
  mesmas interfaces.

## Roadmap

- **Fase 1 (esta):** MVP com domínio, idempotência, validações, testes
  xUnit e CI no GitHub Actions.
- **Fase 2 — profundidade:** PostgreSQL com EF Core, outbox pattern com
  eventos de movimentação, cache Redis para posição, logs estruturados,
  métricas e health checks.
- **Fase 3 — nuvem e número medido:** deploy em AWS (ECS atrás de API
  Gateway) com Terraform, teste de carga e resultados publicados aqui —
  métrica medida, nunca inventada.

## Estrutura

```
src/FundosContaOrdem.Api/       API .NET 8 (Minimal APIs)
  Domain/                       Fundo, Cotista, Movimentacao, Posicao
  Application/                  FundosService + contratos de repositório
  Infrastructure/               Repositórios em memória (Fase 1)
tests/FundosContaOrdem.Tests/   Testes xUnit das regras e da idempotência
docs/adr/                       Decisões de arquitetura registradas
```
