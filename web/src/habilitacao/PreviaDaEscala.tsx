import type { Esquemas } from '../api/cliente';
import { aHora } from '../comum/datas';
import { fraseDaPrevia } from './frases';
import estilos from './PreviaDaEscala.module.css';

/**
 * A escala como sairia agora, para quem já se habilitou (ADR-0026): se a
 * vez dele chegaria, e onde. É uma prévia, e diz isso: até a habilitação
 * fechar, outros se habilitam e desistem, e a fila anda.
 */
export function PreviaDaEscala({ previa }: { readonly previa: Esquemas['PreviaResposta'] }) {
  return (
    <section
      className={`${estilos.previa ?? ''} ${(previa.entraria ? estilos.entraria : estilos.fora) ?? ''}`}
      aria-label="Prévia da escala"
    >
      <p className={estilos.titulo}>Se a escala saísse agora</p>
      <p className={estilos.frase}>{fraseDaPrevia(previa)}</p>
      <p className={estilos.nota}>
        Conta feita {aHora(previa.em)}. Muda até a habilitação fechar, quando outros se habilitam ou desistem.
      </p>
    </section>
  );
}
