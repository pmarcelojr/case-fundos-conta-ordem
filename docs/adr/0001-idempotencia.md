# ADR 0001 — Idempotência em aporte e resgate via `Idempotency-Key`

- **Status:** aceita
- **Data:** 2026-12-17
- **Contexto do case:** API simulada de fundos conta e ordem, dados fictícios

## Contexto

Aporte e resgate são operações financeiras. No mundo real, o cliente pode
não receber a resposta mesmo quando o servidor processou a requisição
(timeout, queda de conexão, retry automático). Se ele repetir a chamada
sem proteção, o investidor aporta ou resgata **duas vezes**.

Precisamos de uma garantia simples de explicar e de testar: repetir a
mesma operação não pode duplicar a movimentação.

## Decisão

Toda chamada de aporte/resgate exige o header **`Idempotency-Key`**, um
identificador único gerado pelo cliente para aquela intenção de operação.

- Primeira chamada com a chave: processa, cria a movimentação, registra a
  chave junto com uma impressão digital dos dados (tipo, fundo, cotista,
  valor) e retorna `201 Created`.
- Repetição com a **mesma chave e os mesmos dados**: não cria nada novo;
  devolve a movimentação original com `"repetida": true` e `200 OK`.
- Mesma chave com **dados diferentes**: `409 Conflict`
  (`idempotencia_conflito`) — a chave já foi consumida por outra intenção.
- Sem o header: `400 Bad Request` (`idempotencia_obrigatoria`).

A regra mora no serviço de aplicação (`FundosService`), não no endpoint
HTTP, para valer também para entradas futuras (fila, job, outro protocolo).

Nesta fatia, o repositório de idempotência é em memória e as operações
financeiras são serializadas com um cadeado, para que "checar a chave +
criar a movimentação + registrar a chave" seja atômico dentro do processo.

## Consequências

**Positivas**

- Retry seguro: o cliente pode repetir até ter certeza do resultado.
- Comportamento testável de forma determinística (ver
  `FundosServiceTests`).
- Contrato explícito na API, igual ao padrão usado por APIs financeiras
  públicas.

**Negativas / limites conhecidos**

- Em memória, as chaves somem ao reiniciar o processo e não funcionam
  entre instâncias. É aceitável para o MVP, não para produção.
- A impressão digital é uma string simples dos campos relevantes; se o
  payload crescer, vale evoluir para hash canônico do corpo da requisição.

## Evolução planejada

Na fatia com PostgreSQL, a chave vira coluna com **índice único** na
tabela de movimentações (ou tabela própria de idempotência), e o registro
acontece na **mesma transação** da movimentação. Assim a garantia passa a
valer entre instâncias e sobrevive a reinícios — sem mudar o contrato da
API nem a regra no serviço.
