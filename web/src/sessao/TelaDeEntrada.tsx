import { useState, type SubmitEvent } from 'react';
import { useNavigate, useSearchParams } from 'react-router';
import { Icone } from '../comum/Icone';
import { AjustesDaLeitura } from '../leitura/AjustesDaLeitura';
import { entrarComASenha, fazerOPrimeiroAcesso, problemaDaSenha, type ResultadoDaEntrada } from './acesso';
import { CampoDeSenha } from './CampoDeSenha';
import { useSessao } from './contexto';
import { destinoSeguro } from './destino';
import estilos from './TelaDeEntrada.module.css';

type Modo = 'trabalhador' | 'primeiro' | 'quadro';

/**
 * A entrada com o que o trabalhador já sabe: a matrícula do crachá e a
 * senha (ADR-0025). Na primeira vez, ele cria a senha confirmando o CPF do
 * cadastro. O escalador e o operador entram pelo usuário. A letra e o
 * contraste já valem aqui: é a primeira tela que se lê. O cartão é o da
 * entrada do sistema de hoje: a marca em cima, o título, as abas, os campos
 * e o botão azul da largura toda.
 */
export function TelaDeEntrada() {
  const { entrar, aviso } = useSessao();
  const navegar = useNavigate();
  const [parametros] = useSearchParams();
  const [modo, definirModo] = useState<Modo>('trabalhador');
  const [login, definirLogin] = useState('');
  const [cpf, definirCpf] = useState('');
  const [senha, definirSenha] = useState('');
  const [repetida, definirRepetida] = useState('');
  const [erro, definirErro] = useState<string | null>(null);
  const [enviando, definirEnviando] = useState(false);

  function trocarDeModo(novo: Modo) {
    definirModo(novo);
    definirSenha('');
    definirRepetida('');
    definirErro(null);
  }

  async function enviar(evento: SubmitEvent<HTMLFormElement>) {
    evento.preventDefault();

    if (modo === 'primeiro') {
      const problema = problemaDaSenha(senha, repetida);

      if (problema) {
        definirErro(problema);

        return;
      }
    }

    definirEnviando(true);
    definirErro(null);
    const resultado: ResultadoDaEntrada =
      modo === 'primeiro'
        ? await fazerOPrimeiroAcesso(login, cpf, senha)
        : await entrarComASenha(login, senha);
    definirEnviando(false);

    if ('problema' in resultado) {
      definirErro(resultado.problema.detalhe ?? resultado.problema.titulo);

      return;
    }

    const motivo = entrar(resultado.token);

    if (motivo) {
      definirErro(motivo);

      return;
    }

    void navegar(destinoSeguro(parametros.get('de')), { replace: true });
  }

  const doTrabalhador = modo !== 'quadro';
  const titulo =
    modo === 'primeiro'
      ? 'Criar a minha senha'
      : modo === 'quadro'
        ? 'Escalador ou operador'
        : 'Minha escala';

  return (
    <main className={estilos.pagina}>
      <AjustesDaLeitura />

      <form
        className={estilos.cartao}
        onSubmit={(evento) => void enviar(evento)}
        aria-labelledby="titulo-entrada"
        noValidate
      >
        <p className={estilos.marca}>
          <span className={estilos.simbolo}>
            <Icone nome="marca" />
          </span>
          Escala dos Avulsos
        </p>

        <div className={estilos.abas} role="group" aria-label="Quem está entrando">
          <button
            type="button"
            aria-pressed={doTrabalhador}
            onClick={() => {
              trocarDeModo('trabalhador');
            }}
          >
            Trabalhador
          </button>
          <button
            type="button"
            aria-pressed={!doTrabalhador}
            onClick={() => {
              trocarDeModo('quadro');
            }}
          >
            Escalador ou operador
          </button>
        </div>

        <h1 id="titulo-entrada">{titulo}</h1>
        {modo === 'primeiro' && (
          <p className={estilos.chamada}>
            Na primeira vez, confirme quem você é com a matrícula e o CPF, e escolha a sua senha.
          </p>
        )}

        {aviso && (
          <p className={estilos.aviso} role="status">
            {aviso}
          </p>
        )}

        <div className={estilos.campo}>
          <label htmlFor="login">{doTrabalhador ? 'Matrícula' : 'Usuário'}</label>
          <input
            id="login"
            inputMode={doTrabalhador ? 'numeric' : 'text'}
            autoComplete="username"
            autoCapitalize="none"
            autoCorrect="off"
            spellCheck={false}
            required
            value={login}
            onChange={(evento) => {
              definirLogin(evento.target.value);
              definirErro(null);
            }}
          />
        </div>

        {modo === 'primeiro' && (
          <div className={estilos.campo}>
            <label htmlFor="cpf">CPF</label>
            <input
              id="cpf"
              inputMode="numeric"
              autoComplete="off"
              required
              placeholder="Só os números servem"
              value={cpf}
              onChange={(evento) => {
                definirCpf(evento.target.value);
                definirErro(null);
              }}
            />
          </div>
        )}

        <CampoDeSenha
          rotulo={modo === 'primeiro' ? 'Senha nova' : 'Senha'}
          valor={senha}
          nova={modo === 'primeiro'}
          descrita={modo === 'primeiro' ? 'regra-da-senha' : undefined}
          aoMudar={(valor) => {
            definirSenha(valor);
            definirErro(null);
          }}
        />

        {modo === 'primeiro' && (
          <>
            <p id="regra-da-senha" className={estilos.regra}>
              Pelo menos 6 letras ou números. Não use a matrícula, o CPF, nem 123456.
            </p>
            <CampoDeSenha
              rotulo="Repita a senha"
              valor={repetida}
              nova
              aoMudar={(valor) => {
                definirRepetida(valor);
                definirErro(null);
              }}
            />
          </>
        )}

        {erro && (
          <p className={estilos.erro} role="alert">
            {erro}
          </p>
        )}

        <button type="submit" disabled={enviando || login.trim() === '' || senha === ''}>
          {enviando ? 'Conferindo…' : modo === 'primeiro' ? 'Criar a senha e entrar' : 'Entrar'}
        </button>

        {modo === 'trabalhador' && (
          <div className={estilos.primeiraVez}>
            <p>
              <strong>Primeira vez aqui?</strong> Crie a sua senha com a matrícula e o CPF.
            </p>
            <button
              type="button"
              className="secundario"
              onClick={() => {
                trocarDeModo('primeiro');
              }}
            >
              Criar a minha senha
            </button>
          </div>
        )}

        {modo === 'primeiro' && (
          <button
            type="button"
            className="secundario"
            onClick={() => {
              trocarDeModo('trabalhador');
            }}
          >
            Já tenho senha
          </button>
        )}

        <p className={estilos.ajuda}>
          {doTrabalhador
            ? 'Esqueceu a senha? Peça ao escalador para liberar um novo primeiro acesso.'
            : 'O usuário e a senha são criados pelo órgão gestor.'}
        </p>
      </form>
    </main>
  );
}
