import { useState } from 'react';
import { api } from '../api/cliente';
import { comoProblema } from '../api/problemas';
import { Atualizacao } from '../comum/Atualizacao';
import { AvisoDeProblema } from '../comum/AvisoDeProblema';
import { Carregando } from '../comum/Carregando';
import { diaCurto, hojeNoPorto } from '../comum/datas';
import { CartaoDaHabilitacao } from './CartaoDaHabilitacao';
import estilos from './TelaDaHabilitacao.module.css';

/**
 * As escalas abertas da categoria dele que ainda não começaram, dia a dia
 * (ADR-0026): em cada uma, os navios, as vagas de cada função com a fila de
 * habilitados, e — para quem já se habilitou — a prévia. Sem precisar saber
 * o dia e o turno de cor. A tela abre no primeiro dia com a habilitação
 * aberta, que é onde há o que fazer.
 */
export function TelaDaHabilitacao() {
  const escalacoes = api.useQuery('get', '/api/eu/habilitacoes');
  const [escolhido, escolher] = useState<string | null>(null);
  const agora = new Date();
  const hoje = hojeNoPorto(agora);
  const lista = escalacoes.data ?? [];
  const dias = [...new Set(lista.map((minha) => minha.periodo.dia))];
  const comJanela = lista.find((minha) => minha.janelaAberta && !minha.escalaFeita)?.periodo.dia;
  const dia = escolhido && dias.includes(escolhido) ? escolhido : (comJanela ?? dias[0]);
  const doDia = lista.filter((minha) => minha.periodo.dia === dia);

  return (
    <section aria-labelledby="titulo-da-habilitacao">
      <h1 id="titulo-da-habilitacao">Escalas abertas</h1>
      <p className="subtitulo">
        Veja os navios e as vagas, e escolha as suas funções. A vez na escala é pelo rodízio, e não por quem
        chega primeiro: não precisa correr.
      </p>

      {escalacoes.isPending && <Carregando rotulo="Buscando as escalas abertas" />}
      {escalacoes.isError && <AvisoDeProblema problema={comoProblema(escalacoes.error)} />}

      {escalacoes.data && (
        <>
          <Atualizacao consulta={escalacoes} oQue="a lista" hoje={hoje} />

          {lista.length === 0 ? (
            <div className="vazio">
              <p>
                <strong>Nenhuma escala aberta para a sua categoria agora.</strong>
              </p>
              <p>O órgão gestor abre a escala de cada período antes da habilitação. Volte mais tarde.</p>
            </div>
          ) : (
            <>
              {dias.length > 1 && (
                <div className={estilos.dias} role="group" aria-label="Escolha o dia">
                  {dias.map((cada) => {
                    const quantas = lista.filter((minha) => minha.periodo.dia === cada).length;

                    return (
                      <button
                        key={cada}
                        type="button"
                        aria-pressed={cada === dia}
                        onClick={() => {
                          escolher(cada);
                        }}
                      >
                        <span className={estilos.dia}>{diaCurto(cada, hoje)}</span>{' '}
                        <span className={estilos.quantas}>
                          {quantas === 1 ? '1 turno' : `${String(quantas)} turnos`}
                        </span>
                      </button>
                    );
                  })}
                </div>
              )}

              <div className={estilos.lista}>
                {doDia.map((minha) => (
                  <CartaoDaHabilitacao
                    key={`${minha.periodo.dia}-${minha.periodo.turno}`}
                    minha={minha}
                    hoje={hoje}
                    agora={agora}
                  />
                ))}
              </div>
            </>
          )}
        </>
      )}
    </section>
  );
}
