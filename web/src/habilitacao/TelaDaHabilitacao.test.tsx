import { screen, waitFor, within } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { http, HttpResponse } from 'msw';
import { afterEach, beforeEach, describe, expect, test, vi } from 'vitest';
import type { Esquemas } from '../api/cliente';
import { abrir } from '../testes/abrir';
import { problemasDeAcessibilidade } from '../testes/acessibilidade';
import {
  manhaDeDezembro,
  noiteQueNaoAbriu,
  tardeAberta,
  tardeComEscala,
  tardeDeFora,
  tardeHabilitado,
} from '../testes/exemplosDaHabilitacao';
import { servidor } from '../testes/servidor';

// Quinta, 05/11/2026, às 8h no porto: a habilitação da tarde está aberta até as 10h.
beforeEach(() => {
  vi.useFakeTimers({ now: new Date('2026-11-05T08:00:00-03:00'), toFake: ['Date'] });
});

afterEach(() => {
  vi.useRealTimers();
});

function responder(lista: Esquemas['MinhaHabilitacaoResposta'][]) {
  servidor.use(http.get('/api/eu/habilitacoes', () => HttpResponse.json(lista)));
}

const tarde = () => screen.findByRole('article', { name: /^Hoje, quinta-feira, 5 de novembro, Tarde/ });

describe('as escalas abertas', () => {
  test('dia a dia, cada uma com a janela e as funções dele já marcadas', async () => {
    responder([tardeAberta, noiteQueNaoAbriu]);
    abrir('/habilitacao');

    const daTarde = await tarde();

    expect(screen.getByRole('heading', { name: 'Escalas abertas', level: 1 })).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Hoje 1 turno' })).toHaveAttribute('aria-pressed', 'true');
    expect(daTarde).toHaveTextContent('Habilitação aberta');
    expect(daTarde).toHaveTextContent('A habilitação fecha hoje, às 10h.');
    expect(within(daTarde).getByRole('checkbox', { name: 'Estivador' })).toBeChecked();
    expect(within(daTarde).getByRole('checkbox', { name: 'Sinaleiro' })).toBeChecked();
    expect(screen.queryByRole('article', { name: /^Amanhã/ })).not.toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'Escalas abertas' })).toHaveAttribute('aria-current', 'page');
    expect(await problemasDeAcessibilidade()).toEqual([]);

    await userEvent.click(screen.getByRole('button', { name: 'Amanhã 1 turno' }));
    const daNoite = screen.getByRole('article', { name: /^Amanhã, sexta-feira, 6 de novembro, Noite/ });

    expect(daNoite).toHaveTextContent('A habilitação abre amanhã, às 7h, e fecha amanhã, às 16h.');
    expect(daNoite).toHaveTextContent('Nenhum navio pediu gente para este período ainda.');
    expect(within(daNoite).queryByRole('checkbox')).not.toBeInTheDocument();
  });

  test('o quadro das vagas mostra cada função com a fila, e os navios abrem com o terminal e os ternos', async () => {
    responder([tardeAberta]);
    abrir('/habilitacao');
    const daTarde = await tarde();
    const quadro = within(daTarde).getByRole('list', { name: 'Vagas e habilitados por função' });

    expect(daTarde).toHaveTextContent('1 navio, 3 vagas, 5 habilitados');
    expect(
      within(quadro)
        .getAllByRole('listitem')
        .map((funcao) => funcao.textContent),
    ).toEqual(['SinaleiroSobra vaga: 1 vaga e 1 habilitado', 'Estivador2 vagas para 5 habilitados']);

    await userEvent.click(within(daTarde).getByText('Ver o navio'));

    expect(daTarde).toHaveTextContent('Atlântico Sul IMO 9876543');
    expect(daTarde).toHaveTextContent('Terminal Cais Leste, berço 4');
    expect(daTarde).toHaveTextContent('Cais Forte Operações Portuárias');
    expect(daTarde).toHaveTextContent('1 terno: Sinaleiro 1, Estivador 2');
    expect(await problemasDeAcessibilidade()).toEqual([]);
  });

  test('habilitado, a prévia diz se ele entraria, e onde; ou por que ficaria de fora', async () => {
    responder([tardeHabilitado]);
    const { unmount } = abrir('/habilitacao');
    const previa = within(await tarde()).getByRole('region', { name: 'Prévia da escala' });

    expect(previa).toHaveTextContent('Se a escala saísse agora');
    expect(previa).toHaveTextContent('Você entraria como sinaleiro, no terno 1 do navio Atlântico Sul.');
    expect(previa).toHaveTextContent('Conta feita às 8h.');
    expect(within(await tarde()).getAllByText(/\(você está nesta fila\)/)).toHaveLength(2);
    unmount();

    responder([tardeDeFora]);
    abrir('/habilitacao');

    expect(within(await tarde()).getByRole('region', { name: 'Prévia da escala' })).toHaveTextContent(
      'Você ficaria de fora: como sinaleiro, o rodízio parou 1 posição antes da sua vez; como estivador, o rodízio parou 3 posições antes da sua vez.',
    );
  });

  test('feita a escala, a prévia some e as funções não se trocam mais', async () => {
    responder([tardeComEscala]);
    abrir('/habilitacao');
    const daTarde = await tarde();

    expect(daTarde).toHaveTextContent('A escala saiu');
    expect(daTarde).toHaveTextContent('Veja se você entrou na tela Minha escala.');
    expect(within(daTarde).queryByRole('region', { name: 'Prévia da escala' })).not.toBeInTheDocument();
    expect(within(daTarde).queryByRole('checkbox')).not.toBeInTheDocument();
  });

  test('habilitar-se manda as funções marcadas, sem versão, e diz como ficou', async () => {
    const pedidos: { readonly corpo: unknown; readonly ifMatch: string | null }[] = [];
    let habilitado = false;
    servidor.use(
      http.get('/api/eu/habilitacoes', () => HttpResponse.json([habilitado ? tardeHabilitado : tardeAberta])),
      http.put('/api/eu/habilitacoes/2026-11-05/Tarde', async ({ request }) => {
        pedidos.push({ corpo: await request.json(), ifMatch: request.headers.get('If-Match') });
        habilitado = true;

        return HttpResponse.json({ ...tardeHabilitado, funcoes: ['Sinaleiro'] });
      }),
    );
    abrir('/habilitacao');
    const daTarde = await tarde();

    await userEvent.click(within(daTarde).getByRole('checkbox', { name: 'Estivador' }));
    await userEvent.click(within(daTarde).getByRole('button', { name: 'Habilitar-me' }));

    expect(await within(daTarde).findByRole('status')).toHaveTextContent(
      'Pronto: você está habilitado como sinaleiro.',
    );
    expect(pedidos).toEqual([{ corpo: { funcoes: ['Sinaleiro'] }, ifMatch: null }]);
    expect(await within(daTarde).findByText('Você está habilitado')).toBeInTheDocument();
  });

  test('habilitado, troca as funções ou desiste; sem mudança, não há o que trocar', async () => {
    let desistiu = false;
    servidor.use(
      http.get('/api/eu/habilitacoes', () => HttpResponse.json([desistiu ? tardeAberta : tardeHabilitado])),
      http.delete('/api/eu/habilitacoes/2026-11-05/Tarde', () => {
        desistiu = true;

        return HttpResponse.json(tardeAberta);
      }),
    );
    abrir('/habilitacao');
    const daTarde = await tarde();

    expect(daTarde).toHaveTextContent(
      'Como sinaleiro e estivador. Pode trocar as funções ou desistir até hoje, às 10h.',
    );
    expect(within(daTarde).getByRole('button', { name: 'Trocar as funções' })).toBeDisabled();

    await userEvent.click(within(daTarde).getByRole('button', { name: 'Desistir da habilitação' }));

    expect(
      await within(daTarde).findByText('Pronto: você desistiu da habilitação para este período.'),
    ).toBeInTheDocument();
    await waitFor(() => {
      expect(within(daTarde).getByRole('button', { name: 'Habilitar-me' })).toBeInTheDocument();
    });
  });

  test('a função que ele não pode exercer vem desmarcada, com o motivo — antes de ele tentar', async () => {
    responder([manhaDeDezembro]);
    abrir('/habilitacao');

    const dezembro = await screen.findByRole('article', { name: /^Terça-feira, 1 de dezembro, Manhã/ });
    const estivador = within(dezembro).getByRole('checkbox', { name: 'Estivador' });

    expect(estivador).toBeDisabled();
    expect(estivador).not.toBeChecked();
    expect(estivador).toHaveAccessibleDescription('Não pode: o exame médico (ASO) vale só até 30/11/2026.');
    expect(within(dezembro).getByRole('button', { name: 'Habilitar-me' })).toBeDisabled();
    expect(await problemasDeAcessibilidade()).toEqual([]);
  });

  test('o que o domínio recusa aparece com a frase dele', async () => {
    servidor.use(
      http.get('/api/eu/habilitacoes', () => HttpResponse.json([tardeAberta])),
      http.put('/api/eu/habilitacoes/2026-11-05/Tarde', () =>
        HttpResponse.json(
          {
            title: 'O pedido fere uma regra do trabalho portuário.',
            status: 422,
            detail:
              'A habilitação para a escala da estiva de 05/11/2026, das 13h às 19h, fechou em 05/11/2026, às 10h.',
          },
          { status: 422, headers: { 'Content-Type': 'application/problem+json' } },
        ),
      ),
    );
    abrir('/habilitacao');

    await userEvent.click(within(await tarde()).getByRole('button', { name: 'Habilitar-me' }));

    expect(await screen.findByRole('alert')).toHaveTextContent('fechou em 05/11/2026, às 10h.');
  });

  test('sem escala aberta, diz que o órgão gestor ainda vai abrir', async () => {
    responder([]);
    abrir('/habilitacao');

    expect(await screen.findByText('Nenhuma escala aberta para a sua categoria agora.')).toBeInTheDocument();
  });
});
