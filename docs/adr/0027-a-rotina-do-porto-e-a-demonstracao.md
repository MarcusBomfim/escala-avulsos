# ADR-0027 — A rotina do porto e a demonstração

**Status:** aceita

## Contexto

Cada escalação era aberta pelo escalador, período a período, e cada escala era feita por ele, na hora em que a habilitação fechava. No porto, isso acontece quatro vezes por dia, todo dia, para cada categoria. Esquecer uma escalação deixa a categoria sem trabalho no turno.

E quem abria o aplicativo pela primeira vez via uma escala aberta, ou nenhuma. Era pouco para entender como o porto anda.

## Decisão

- **A rotina do porto** (`Rotina.RotinaDoPorto`) faz duas coisas a cada volta:
  - **abre as escalações** de cada período, de hoje até `Rotina:DiasAFrente` dias à frente (2 por padrão), que ainda não começou. Abre só para as categorias que têm trabalhador;
  - **faz a escala** de cada escalação cuja habilitação fechou e cujo período ainda não começou, na ordem dos períodos. Cada escala parte do rodízio em que a anterior parou.
- **A feitura da escala é uma só** (`FeituraDaEscala`): o escalador pela API e a rotina usam o mesmo código, com a mesma gravação pela versão do rodízio (ADR-0013).
- **Fazer de novo não faz nada.** A escalação que já existe não é aberta outra vez, e a escala que já saiu é recusada pelo banco. Dois servidores com a rotina, ou o escalador fazendo pela API no mesmo minuto, não escalam duas vezes.
- **A rotina vem desligada** (`Rotina:Ligada`), porque nos testes quem abre e escala é o teste, na hora que ele escolhe. O compose e o ambiente de desenvolvimento a ligam. Ligada, ela gira a cada `Rotina:Intervalo` (1 minuto), e o laço dela entra na saúde viva (ADR-0022).
- **A demonstração** (`demonstracao`, na linha de comando da API, ou `Ensaio:ArquivoDaDemonstracao` no ensaio) monta um porto inventado:
  - 60 estivadores registrados e 12 cadastrados, com funções sorteadas;
  - três operadores com seus navios;
  - as escalações dos próximos dias e de dois a três navios por período;
  - sete em cada dez trabalhadores habilitados onde a janela já abriu.
- **A demonstração tem semente fixa e não duplica**: quem já existe fica como está, e as requisições só entram nos períodos sem nenhuma.
  - Ela cria o acesso do escalador e dos três operadores, com senhas sorteadas, mostradas uma vez só.
  - Os três primeiros registrados nunca se habilitam sozinhos: são para quem entra se habilitar com as próprias mãos.
- **Os dados da demonstração são inventados.** Os documentos só passam nas contas dos dígitos verificadores.

## Consequências

- **O porto anda sozinho**: quem abre o aplicativo encontra as escalas dos próximos dois dias, e a escala sai na hora, sem o escalador.
- **O escalador ainda pode fazer a escala pela API** antes da rotina. A que chegar primeiro vale, e a outra recebe 409, ou nada, no caso da rotina.
- **Uma escala que o domínio recusa fica no registro** como aviso, e a rotina tenta de novo na volta seguinte, até o período começar.
