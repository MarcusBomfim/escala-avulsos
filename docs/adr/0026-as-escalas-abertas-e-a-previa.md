# ADR-0026 — As escalas abertas e a prévia

**Status:** aceita

## Contexto

O trabalhador se habilitava sabendo o dia e o turno de cor (ADR-0015). A tela mostrava a janela e as funções, mas não mostrava o que o faz decidir: que navio está no cais, quantas vagas de cada função existem e quantos colegas já se habilitaram. Na escala de papel do sindicato, isso está pregado no quadro.

E, até a escala sair, ele não sabia se a vez dele chegaria.

## Decisão

- **A lista das escalas abertas** (`GET /api/eu/habilitacoes`) traz cada escalação da categoria dele que ainda não começou, com:
  - os navios: o nome e o IMO, o terminal e o berço, o operador e os ternos com as vagas de cada função. Entram só as requisições abertas; a cancelada sai;
  - as vagas de cada função somadas no período, e quantos se habilitaram nelas até agora;
  - quantos se habilitaram ao todo, e se a escala já saiu.
- **A prévia**: para quem está habilitado e enquanto a escala não saiu, a escala como sairia agora, pelo mesmo algoritmo e com o mesmo rodízio (`Escalador.Previa`). Ela diz:
  - se ele entraria;
  - a vaga, com a função, o terno e o navio, ou os motivos de ter ficado de fora;
  - o instante a que se refere.
- **A prévia não grava nada** e não confere os prazos, porque é uma pergunta e não a escala. A escala de verdade continua com as verificações de tempo (`Escalador.Escalar`).
- **Quem não está habilitado não tem prévia**: ele não estaria na escala.
- **A vez continua do rodízio.** A prévia só a mostra antes. Quem chega primeiro não passa na frente.

## Consequências

- **A prévia muda até a habilitação fechar.** Outro trabalhador que se habilita, desiste ou troca de função muda a fila. A tela diz o instante da prévia e que ela não é a escala.
- **A lista lê mais.** Ela traz as requisições da categoria de uma vez e o rodízio uma vez por pedido. A prévia de cada escalação lê os habilitados e as jornadas deles. São poucas escalações abertas, e a leitura é só de quem pediu.
- **A prévia é o mesmo código da escala**, e por isso não há como as duas discordarem sobre o mesmo instante.
