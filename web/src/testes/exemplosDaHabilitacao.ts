import type { Esquemas } from '../api/cliente';
import { noiteDeSexta, situacao, tardeDeQuinta, vaga } from './exemplos';

/*
 * As escalas abertas em que o Antônio pode se habilitar, como a API as
 * devolve: a tarde de quinta, com a habilitação aberta da 1h às 10h e o
 * Atlântico Sul pedindo um sinaleiro e dois estivadores; a noite de sexta,
 * que ainda não abriu e não tem navio; e a manhã de 1º de dezembro, quando o
 * exame dele já terá vencido.
 */

const SemNavios = { navios: [], vagas: [], habilitados: 0, escalaFeita: false, previa: null };

const AtlanticoSul: Esquemas['NavioDaEscalaResposta'] = {
  navio: { nome: 'Atlântico Sul', imo: 'IMO 9876543' },
  local: { terminal: 'Terminal Cais Leste', berco: '4' },
  operador: { nome: 'Cais Forte Operações Portuárias', cnpj: '11.222.333/0001-81' },
  ternos: [
    {
      numero: 1,
      vagas: [
        { funcao: 'Sinaleiro', quantidade: 1 },
        { funcao: 'Estivador', quantidade: 2 },
      ],
    },
  ],
  totalDeVagas: 3,
};

const DoAntonio: Esquemas['OpcaoDeFuncao'][] = [
  { funcao: 'Estivador', pode: true, motivos: [] },
  { funcao: 'Sinaleiro', pode: true, motivos: [] },
];

export const tardeAberta: Esquemas['MinhaHabilitacaoResposta'] = {
  periodo: tardeDeQuinta,
  abreEm: '2026-11-05T01:00:00-03:00',
  fechaEm: '2026-11-05T10:00:00-03:00',
  janelaAberta: true,
  habilitado: false,
  funcoes: [],
  em: null,
  opcoes: DoAntonio,
  navios: [AtlanticoSul],
  vagas: [
    { funcao: 'Sinaleiro', vagas: 1, habilitados: 1 },
    { funcao: 'Estivador', vagas: 2, habilitados: 5 },
  ],
  habilitados: 5,
  escalaFeita: false,
  previa: null,
};

/** Habilitado como sinaleiro e estivador, às 8h: a prévia diz que entraria como sinaleiro. */
export const tardeHabilitado: Esquemas['MinhaHabilitacaoResposta'] = {
  ...tardeAberta,
  habilitado: true,
  funcoes: ['Sinaleiro', 'Estivador'],
  em: '2026-11-05T08:00:00-03:00',
  vagas: [
    { funcao: 'Sinaleiro', vagas: 1, habilitados: 2 },
    { funcao: 'Estivador', vagas: 2, habilitados: 6 },
  ],
  habilitados: 6,
  previa: {
    em: '2026-11-05T08:00:00-03:00',
    entraria: true,
    situacao: situacao(4127, 'Antônio Ferreira', 'Antônio Ferreira (matrícula 4127) está na escala.', {
      vaga: vaga('Sinaleiro'),
    }),
  },
};

/** O Carlos, habilitado na mesma tarde: a prévia diz que ficaria de fora, e por quê. */
export const tardeDeFora: Esquemas['MinhaHabilitacaoResposta'] = {
  ...tardeHabilitado,
  previa: {
    em: '2026-11-05T08:00:00-03:00',
    entraria: false,
    situacao: situacao(4152, 'Carlos Mota', 'Carlos Mota (matrícula 4152) ficou fora da escala.', {
      motivos: [
        {
          tipo: 'NaoAlcancado',
          funcao: 'Sinaleiro',
          descricao: 'como sinaleiro, o rodízio parou 1 posição antes da sua vez',
        },
        {
          tipo: 'NaoAlcancado',
          funcao: 'Estivador',
          descricao: 'como estivador, o rodízio parou 3 posições antes da sua vez',
        },
      ],
    }),
  },
};

/** A tarde depois das 10h, com a escala feita: sem prévia, a resposta está em Minha escala. */
export const tardeComEscala: Esquemas['MinhaHabilitacaoResposta'] = {
  ...tardeHabilitado,
  janelaAberta: false,
  escalaFeita: true,
  previa: null,
};

export const noiteQueNaoAbriu: Esquemas['MinhaHabilitacaoResposta'] = {
  periodo: noiteDeSexta,
  abreEm: '2026-11-06T07:00:00-03:00',
  fechaEm: '2026-11-06T16:00:00-03:00',
  janelaAberta: false,
  habilitado: false,
  funcoes: [],
  em: null,
  opcoes: DoAntonio,
  ...SemNavios,
};

const ExameVencido = 'o exame médico (ASO) vale só até 30/11/2026';

export const manhaDeDezembro: Esquemas['MinhaHabilitacaoResposta'] = {
  periodo: {
    dia: '2026-12-01',
    turno: 'Manha',
    descricao: '01/12/2026, das 7h às 13h',
    inicio: '2026-12-01T07:00:00-03:00',
    fim: '2026-12-01T13:00:00-03:00',
  },
  abreEm: '2026-11-30T19:00:00-03:00',
  fechaEm: '2026-12-01T04:00:00-03:00',
  janelaAberta: true,
  habilitado: false,
  funcoes: [],
  em: null,
  opcoes: [
    { funcao: 'Estivador', pode: false, motivos: [ExameVencido] },
    { funcao: 'Sinaleiro', pode: false, motivos: [ExameVencido] },
  ],
  ...SemNavios,
};
