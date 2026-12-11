import { http } from '../api/cliente';
import { comoProblema, type Problema } from '../api/problemas';

/** O que a entrada devolve: o token para a sessão, ou o problema para mostrar. */
export type ResultadoDaEntrada = { readonly token: string } | { readonly problema: Problema };

/**
 * A entrada pela matrícula, ou pelo usuário, e pela senha (ADR-0025). A
 * senha errada volta como 422, com quantas tentativas restam; o bloqueio
 * como 423, com a hora de tentar de novo — a frase pronta, da API.
 */
export async function entrarComASenha(login: string, senha: string): Promise<ResultadoDaEntrada> {
  return comoResultado(() => http.POST('/api/acesso/entrada', { body: { login: login.trim(), senha } }));
}

/** O primeiro acesso do trabalhador: a matrícula, o CPF do cadastro, e a senha que ele escolheu. */
export async function fazerOPrimeiroAcesso(
  matricula: string,
  cpf: string,
  senha: string,
): Promise<ResultadoDaEntrada> {
  return comoResultado(() =>
    http.POST('/api/acesso/primeiro', { body: { matricula: matricula.trim(), cpf: cpf.trim(), senha } }),
  );
}

async function comoResultado(
  pedir: () => Promise<{ data?: { token: string }; error?: unknown }>,
): Promise<ResultadoDaEntrada> {
  try {
    const { data, error } = await pedir();

    return data ? { token: data.token } : { problema: comoProblema(error) };
  } catch (erro) {
    return { problema: comoProblema(erro) };
  }
}

/** As senhas que a API recusa, conferidas antes de enviar — a API confere de novo, e é ela quem decide. */
export function problemaDaSenha(senha: string, repetida: string): string | null {
  if (senha.length < 6) {
    return 'A senha precisa ter pelo menos 6 letras ou números.';
  }

  if (senha !== repetida) {
    return 'As duas senhas não são iguais. Digite a mesma senha nos dois campos.';
  }

  return null;
}
