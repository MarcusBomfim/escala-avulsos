# ADR-0025 — A entrada pela matrícula e pela senha

**Status:** aceita

## Contexto

Até aqui, o aplicativo entrava com um token colado numa caixa de texto (ADR-0017). O token sai de um provedor de identidade, e para quem desenvolve isso basta. Para o estivador de sessenta anos, não basta: um texto de trezentos caracteres assusta, e ele não sabe de onde tirar outro quando o primeiro vence.

O trabalhador já conhece dois números: a matrícula, que está no crachá, e o CPF. O escalador e o operador trabalham num computador do escritório e estão acostumados a usuário e senha.

## Decisão

- **A API guarda acessos e emite os tokens.** O acesso é um agregado novo (`Dominio.Acessos.Acesso`), na tabela `escala.acessos`:
  - o login: a matrícula do trabalhador, ou um usuário de 3 a 40 letras para o escalador e o operador;
  - o papel, o nome, e a matrícula ou o CNPJ;
  - a senha guardada, as senhas erradas seguidas e até quando o acesso fica bloqueado.
- **A senha nunca é guardada ela mesma.** Fica o resumo PBKDF2-SHA512, com 210 mil voltas e um sal de 16 bytes sorteado a cada senha, no formato `pbkdf2-sha512$voltas$sal$resumo`. A comparação gasta sempre o mesmo tempo.
- **A senha é fácil de lembrar, mas não fácil de adivinhar**: de 6 a 64 caracteres, letras ou números. Ficam de fora:
  - um caractere repetido (`111111`);
  - uma sequência (`123456`, `654321`);
  - a matrícula e o CPF, que outras pessoas sabem.
- **O primeiro acesso do trabalhador confere o CPF do cadastro** (`POST /api/acesso/primeiro`). A matrícula que não existe e o CPF de outra pessoa dão a mesma resposta: o primeiro acesso não diz quem está no cadastro. O segundo primeiro acesso da mesma matrícula é 409.
- **A entrada** (`POST /api/acesso/entrada`) devolve o token, até quando ele vale, o papel e o nome.
  - A senha errada é 422, e não 401: o aplicativo trata o 401 como "o acesso venceu" e volta à entrada.
  - A resposta não diz se o erro foi da matrícula ou da senha, mas diz quantas tentativas restam.
  - O login que não existe gasta o mesmo tempo de uma senha conferida.
- **Cinco senhas erradas seguidas bloqueiam o acesso por quinze minutos** (423, com `bloqueadoAte` e `Retry-After`). No bloqueio, nem a senha certa entra. A senha certa zera a conta.
- **Esqueceu a senha, o escalador libera um novo primeiro acesso** (`DELETE /api/trabalhadores/{matricula}/acesso`). O trabalhador refaz o primeiro com o CPF. Ninguém fica sabendo a senha de ninguém.
- **Quem entrou troca a senha** (`PUT /api/acesso/senha`), conferindo a de agora.
- **O token emitido é o mesmo de sempre**, com o papel, o nome e a matrícula ou o CNPJ, mais o `sub` com o login. Ele é assinado com a chave simétrica da configuração do JWT, e por isso quem emite e quem confere não discordam.
  - Vale 30 dias para o trabalhador, porque o celular é dele, e 12 horas para o escalador e o operador.
  - Sem chave simétrica, a API está ligada a um provedor de fora: a entrada pela senha responde 503, e os tokens do provedor continuam valendo.
- **A entrada e o primeiro acesso são os dois únicos endpoints sem token.** Eles declaram por quê (`AbertoParaQuemNaoEntrou`), e o teste dos endpoints recusa qualquer outro anônimo. O documento OpenAPI os marca com a segurança vazia.
- **Cada endereço faz até 20 tentativas por minuto** na API (429), e 10 no nginx, com folga de 5. Atrás do nginx, a API só lê o `X-Forwarded-For` das redes configuradas em `Acesso:RedesDoProxy`. Sem essa configuração, quem contaria seria o endereço do proxy, e o limite valeria para o porto inteiro.
- **O escalador e os operadores ganham acesso pela linha de comando**: `criar-acesso escalador LOGIN "NOME"` e `criar-acesso operador LOGIN "NOME" CNPJ`. A senha vem de `ESCALA_SENHA`, ou é pedida no terminal, e nunca vai na linha de comando.

## Consequências

- **O aplicativo entra com o que o trabalhador já sabe.** A caixa do token sai da tela.
- **A API passa a guardar segredos.** O resumo da senha é lento de propósito: 210 mil voltas custam cerca de 100 ms por entrada, e é a entrada que paga, uma vez a cada trinta dias.
- **O bloqueio pode ser usado contra alguém**: quem sabe a matrícula de outro pode bloqueá-lo por quinze minutos. Pesou a favor ser curto, e a escala não fechar em quinze minutos.
- **Trocar a chave do JWT derruba todos os acessos**, e cada um entra de novo com a senha. As senhas continuam valendo.
