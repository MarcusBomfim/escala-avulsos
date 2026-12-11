import { useState, type SubmitEvent } from 'react';
import { api } from '../api/cliente';
import { comoProblema } from '../api/problemas';
import { AvisoDeProblema } from '../comum/AvisoDeProblema';
import { problemaDaSenha } from '../sessao/acesso';
import { CampoDeSenha } from '../sessao/CampoDeSenha';
import estilos from './TelaDoMeuCadastro.module.css';

/**
 * Trocar a senha, conferindo a de agora (ADR-0025). Quem entrou com o
 * celular de outra pessoa olhando, ou quer uma senha mais fácil de lembrar,
 * troca aqui, sem o órgão gestor.
 */
export function TrocaDaSenha() {
  const [atual, definirAtual] = useState('');
  const [nova, definirNova] = useState('');
  const [repetida, definirRepetida] = useState('');
  const [erro, definirErro] = useState<string | null>(null);
  const [feito, definirFeito] = useState(false);
  const trocar = api.useMutation('put', '/api/acesso/senha', {
    onSuccess: () => {
      definirAtual('');
      definirNova('');
      definirRepetida('');
      definirFeito(true);
    },
  });

  function mudou(definir: (valor: string) => void) {
    return (valor: string) => {
      definir(valor);
      definirErro(null);
      definirFeito(false);
      trocar.reset();
    };
  }

  function enviar(evento: SubmitEvent<HTMLFormElement>) {
    evento.preventDefault();
    const problema = problemaDaSenha(nova, repetida);

    if (problema) {
      definirErro(problema);

      return;
    }

    trocar.mutate({ body: { atual, nova } });
  }

  return (
    <section className={estilos.parte} aria-labelledby="titulo-da-senha">
      <h2 id="titulo-da-senha">Senha</h2>
      <form className={estilos.senha} onSubmit={enviar} noValidate>
        <CampoDeSenha rotulo="Senha de agora" valor={atual} aoMudar={mudou(definirAtual)} />
        <CampoDeSenha rotulo="Senha nova" valor={nova} nova aoMudar={mudou(definirNova)} />
        <CampoDeSenha rotulo="Repita a senha nova" valor={repetida} nova aoMudar={mudou(definirRepetida)} />

        {erro && (
          <p className={estilos.erroDaSenha} role="alert">
            {erro}
          </p>
        )}
        {trocar.isError && <AvisoDeProblema problema={comoProblema(trocar.error)} />}
        {feito && <p role="status">Pronto: a senha foi trocada. Na próxima entrada, use a nova.</p>}

        <button type="submit" disabled={trocar.isPending || atual === '' || nova === ''}>
          Trocar a senha
        </button>
      </form>
    </section>
  );
}
