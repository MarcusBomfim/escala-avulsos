import { screen } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { http, HttpResponse } from 'msw';
import { describe, expect, test, vi } from 'vitest';
import type { Esquemas } from '../api/cliente';
import { abrir } from '../testes/abrir';
import { problemasDeAcessibilidade } from '../testes/acessibilidade';
import { servidor } from '../testes/servidor';
import { tokenDeTeste } from '../testes/tokens';
import { lerToken } from './token';

function acesso(token = tokenDeTeste()): Esquemas['AcessoResposta'] {
  return { token, venceEm: '2027-01-09T11:00:00Z', papel: 'trabalhador', nome: 'Antônio Ferreira' };
}

async function digitar(rotulo: string, texto: string) {
  await userEvent.type(screen.getByLabelText(rotulo), texto);
}

describe('a entrada', () => {
  test('sem sessão, a escala manda para a entrada; com a matrícula e a senha, volta para onde ia', async () => {
    let pedido: unknown;
    servidor.use(
      http.get('/api/eu/escalas', () => HttpResponse.json([])),
      http.post('/api/acesso/entrada', async ({ request }) => {
        pedido = await request.json();

        return HttpResponse.json(acesso());
      }),
    );
    const { roteador } = abrir('/', { token: null });

    expect(await screen.findByRole('heading', { name: 'Minha escala', level: 1 })).toBeInTheDocument();
    expect(roteador.state.location.pathname).toBe('/entrar');
    expect(await problemasDeAcessibilidade()).toEqual([]);

    await digitar('Matrícula', ' 4127 ');
    await digitar('Senha', 'maré-alta-77');
    await userEvent.click(screen.getByRole('button', { name: 'Entrar' }));

    expect(await screen.findByText('Nenhuma escala nestes dias.')).toBeInTheDocument();
    expect(pedido).toEqual({ login: '4127', senha: 'maré-alta-77' });
    expect(roteador.state.location.pathname).toBe('/');
    expect(screen.getByText('Antônio Ferreira')).toBeInTheDocument();
    expect(lerToken()).not.toBeNull();
  });

  test('a senha errada diz quantas tentativas restam, com a frase da API', async () => {
    servidor.use(
      http.post('/api/acesso/entrada', () =>
        HttpResponse.json(
          {
            title: 'A matrícula ou a senha não conferem.',
            status: 422,
            detail:
              'A matrícula ou a senha não conferem. Restam 4 tentativas antes de o acesso ficar bloqueado por 15 minutos.',
          },
          { status: 422, headers: { 'Content-Type': 'application/problem+json' } },
        ),
      ),
    );
    abrir('/entrar', { token: null });

    await digitar('Matrícula', '4127');
    await digitar('Senha', 'errada');
    await userEvent.click(screen.getByRole('button', { name: 'Entrar' }));

    expect(await screen.findByRole('alert')).toHaveTextContent('Restam 4 tentativas');
    expect(lerToken()).toBeNull();
  });

  test('o botão mostra a senha digitada, e esconde de novo', async () => {
    abrir('/entrar', { token: null });

    await digitar('Senha', 'maré-alta-77');
    expect(screen.getByLabelText('Senha')).toHaveAttribute('type', 'password');

    await userEvent.click(screen.getByRole('button', { name: 'Mostrar senha' }));
    expect(screen.getByLabelText('Senha')).toHaveAttribute('type', 'text');

    await userEvent.click(screen.getByRole('button', { name: 'Esconder senha' }));
    expect(screen.getByLabelText('Senha')).toHaveAttribute('type', 'password');
  });

  test('na primeira vez, cria a senha com a matrícula e o CPF, e já entra', async () => {
    let pedido: unknown;
    servidor.use(
      http.get('/api/eu/escalas', () => HttpResponse.json([])),
      http.post('/api/acesso/primeiro', async ({ request }) => {
        pedido = await request.json();

        return HttpResponse.json(acesso());
      }),
    );
    const { roteador } = abrir('/entrar', { token: null });

    await userEvent.click(screen.getByRole('button', { name: 'Criar a minha senha' }));
    expect(screen.getByRole('heading', { name: 'Criar a minha senha', level: 1 })).toBeInTheDocument();
    expect(await problemasDeAcessibilidade()).toEqual([]);

    await digitar('Matrícula', '4127');
    await digitar('CPF', '529.984.127-26');
    await digitar('Senha nova', 'maré-alta-77');
    await digitar('Repita a senha', 'maré-alta-7');
    await userEvent.click(screen.getByRole('button', { name: 'Criar a senha e entrar' }));

    expect(screen.getByRole('alert')).toHaveTextContent('As duas senhas não são iguais.');
    expect(pedido).toBeUndefined();

    await digitar('Repita a senha', '7');
    await userEvent.click(screen.getByRole('button', { name: 'Criar a senha e entrar' }));

    expect(await screen.findByText('Nenhuma escala nestes dias.')).toBeInTheDocument();
    expect(pedido).toEqual({ matricula: '4127', cpf: '529.984.127-26', senha: 'maré-alta-77' });
    expect(roteador.state.location.pathname).toBe('/');
  });

  test('o escalador entra pelo usuário, na outra aba', async () => {
    let pedido: unknown;
    servidor.use(
      http.post('/api/acesso/entrada', async ({ request }) => {
        pedido = await request.json();

        return HttpResponse.json({
          ...acesso(tokenDeTeste({ role: 'escalador', name: 'Escala do dia', matricula: undefined })),
          papel: 'escalador',
        });
      }),
      http.get('/api/quadro', () => HttpResponse.json([])),
    );
    abrir('/entrar', { token: null });

    await userEvent.click(screen.getByRole('button', { name: 'Escalador ou operador' }));
    expect(screen.getByRole('button', { name: 'Escalador ou operador' })).toHaveAttribute(
      'aria-pressed',
      'true',
    );

    await digitar('Usuário', 'escalador');
    await digitar('Senha', 'cais-do-porto');
    await userEvent.click(screen.getByRole('button', { name: 'Entrar' }));

    await vi.waitFor(() => {
      expect(pedido).toEqual({ login: 'escalador', senha: 'cais-do-porto' });
    });
  });

  test('a letra e o contraste já se ajustam na entrada', () => {
    abrir('/entrar', { token: null });

    expect(screen.getByRole('button', { name: 'Letra: normal' })).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Contraste alto' })).toBeInTheDocument();
  });

  test('a API recusando o token, volta para a entrada dizendo por quê, e esquece o token', async () => {
    servidor.use(http.get('/api/eu/escalas', () => new HttpResponse(null, { status: 401 })));
    abrir('/');

    expect(await screen.findByText('O seu acesso venceu. Entre de novo.')).toBeInTheDocument();
    expect(lerToken()).toBeNull();
  });

  test('sair apaga o token e a escala guardada no aparelho', async () => {
    servidor.use(http.get('/api/eu/escalas', () => HttpResponse.json([])));
    localStorage.setItem('escala-avulsos.consultas', '{"guardado":true}');
    const { roteador } = abrir('/');

    await userEvent.click(await screen.findByRole('button', { name: 'Sair do aplicativo' }));

    expect(roteador.state.location.pathname).toBe('/entrar');
    expect(lerToken()).toBeNull();
    expect(localStorage.getItem('escala-avulsos.consultas')).toBeNull();
  });

  test('entrar apaga a escala que outro deixou guardada no aparelho', async () => {
    servidor.use(
      http.get('/api/eu/escalas', () => HttpResponse.json([])),
      http.post('/api/acesso/entrada', () => HttpResponse.json(acesso())),
    );
    localStorage.setItem('escala-avulsos.consultas', '{"de":"Carlos Mota"}');
    abrir('/entrar', { token: null });

    await digitar('Matrícula', '4127');
    await digitar('Senha', 'maré-alta-77');
    await userEvent.click(screen.getByRole('button', { name: 'Entrar' }));

    await vi.waitFor(() => {
      expect(localStorage.getItem('escala-avulsos.consultas')).toBeNull();
    });
  });
});
