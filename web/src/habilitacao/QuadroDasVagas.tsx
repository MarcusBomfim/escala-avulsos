import type { Esquemas } from '../api/cliente';
import { filaDaFuncao } from './frases';
import estilos from './QuadroDasVagas.module.css';

/**
 * O quadro das vagas do período, como o pregado no sindicato: cada função,
 * as vagas somadas dos navios e quantos já se habilitaram nela. A régua
 * mostra quanto da fila cabe nas vagas — cheia, sobra vaga —, e a frase ao
 * lado diz o mesmo por escrito: a régua nunca sozinha.
 */
export function QuadroDasVagas({
  vagas,
  minhas,
}: {
  readonly vagas: readonly Esquemas['VagasDaFuncaoResposta'][];
  /** As funções em que ele está habilitado, para marcar as filas dele. */
  readonly minhas: readonly string[];
}) {
  return (
    <ul className={estilos.quadro} aria-label="Vagas e habilitados por função">
      {vagas.map((funcao) => {
        const cabe = funcao.habilitados === 0 ? 1 : Math.min(1, funcao.vagas / funcao.habilitados);
        const sobra = funcao.habilitados <= funcao.vagas;
        const minha = minhas.includes(funcao.funcao);

        return (
          <li key={funcao.funcao} className={estilos.funcao}>
            <span className={estilos.nome}>
              {funcao.funcao}
              {minha && <span className={estilos.minha}> (você está nesta fila)</span>}
            </span>
            <span className={estilos.fila}>{filaDaFuncao(funcao)}</span>
            <span className={estilos.regua} aria-hidden="true">
              <span
                className={sobra ? estilos.sobra : estilos.cabe}
                style={{ inlineSize: `${String(Math.max(cabe * 100, 4))}%` }}
              />
            </span>
          </li>
        );
      })}
    </ul>
  );
}
