import type { Esquemas } from '../api/cliente';
import estilos from './NaviosDaEscala.module.css';

type NavioDaEscala = Esquemas['NavioDaEscalaResposta'];

/** "Estivador 12, Sinaleiro 2": as vagas de cada função do navio, somados os ternos, na ordem em que aparecem. */
function vagasDoNavio(navio: NavioDaEscala): string {
  const porFuncao = new Map<string, number>();

  for (const vagas of navio.ternos.flatMap((terno) => terno.vagas)) {
    porFuncao.set(vagas.funcao, (porFuncao.get(vagas.funcao) ?? 0) + vagas.quantidade);
  }

  return [...porFuncao].map(([funcao, quantidade]) => `${funcao} ${String(quantidade)}`).join(', ');
}

/**
 * Os navios que pedem gente no período, fechados num "ver" para o cartão
 * não ficar comprido: quem quer saber onde vai trabalhar abre. Cada um com
 * o terminal e o berço, a empresa, os ternos e as vagas.
 */
export function NaviosDaEscala({ navios }: { readonly navios: readonly NavioDaEscala[] }) {
  if (navios.length === 0) {
    return <p className={estilos.nenhum}>Nenhum navio pediu gente para este período ainda.</p>;
  }

  return (
    <details className={estilos.navios}>
      <summary>{navios.length === 1 ? 'Ver o navio' : `Ver os ${String(navios.length)} navios`}</summary>
      <ul>
        {navios.map((navio) => (
          <li key={`${navio.navio.imo}-${navio.local.terminal}`} className={estilos.navio}>
            <p className={estilos.nome}>
              {navio.navio.nome} <span className={estilos.imo}>{navio.navio.imo}</span>
            </p>
            <p>
              {navio.local.terminal}
              {navio.local.berco ? `, berço ${navio.local.berco}` : ''}
            </p>
            <p className={estilos.empresa}>{navio.operador.nome}</p>
            <p>
              {navio.ternos.length === 1 ? '1 terno' : `${String(navio.ternos.length)} ternos`}:{' '}
              {vagasDoNavio(navio)}
            </p>
          </li>
        ))}
      </ul>
    </details>
  );
}
