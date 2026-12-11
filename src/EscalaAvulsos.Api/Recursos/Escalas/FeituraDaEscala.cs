using EscalaAvulsos.Api.Hospedagem;
using EscalaAvulsos.Api.Recursos.Escalacoes;
using EscalaAvulsos.Dominio.Escalacoes;
using EscalaAvulsos.Dominio.Periodos;
using EscalaAvulsos.Dominio.Trabalhadores;
using EscalaAvulsos.Infraestrutura.Persistencia.Repositorios;

namespace EscalaAvulsos.Api.Recursos.Escalas;

/// <summary>
/// Fazer a escala de uma escalação: ler o que a escala precisa — a
/// escalação, as requisições do período, os habilitados, o rodízio da
/// categoria e as jornadas deles —, escalar pelo domínio e gravar com a
/// versão do rodízio que leu (ADR-0013). O escalador faz pela API; a rotina
/// do porto, quando a habilitação fecha (ADR-0027).
/// </summary>
internal sealed class FeituraDaEscala(
    RepositorioDeEscalacoes escalacoes,
    RepositorioDeRequisicoes requisicoes,
    RepositorioDeTrabalhadores trabalhadores,
    RepositorioDeEscalas escalas,
    ConfiguracaoDoPorto porto,
    TimeProvider relogio)
{
    /// <returns>A escala feita, e a versão gravada.</returns>
    public Task<(Escala Escala, int Versao)> Fazer(Categoria categoria, Periodo periodo, CancellationToken cancelamento) =>
        Repeticao.AteGravar(async () =>
        {
            var escalacao = (await LeituraDaEscalacao.Ler(escalacoes, categoria, periodo, cancelamento)).Agregado;
            var doPeriodo = await requisicoes.DoPeriodo(categoria, periodo, cancelamento);
            var habilitados = await trabalhadores.Obter(escalacao.Habilitacoes.Select(habilitacao => habilitacao.Trabalhador), cancelamento);
            var rodizio = await escalas.RodizioDa(categoria, cancelamento);
            var jornadas = await escalas.JornadasPerto(habilitados.Select(trabalhador => trabalhador.Id), periodo, porto.Descanso, cancelamento);

            var feita = Escalador.Escalar(escalacao, doPeriodo, habilitados, jornadas, rodizio.Agregado, porto.Descanso, relogio.GetUtcNow());

            return (feita, await escalas.Adicionar(feita, rodizio.Versao, cancelamento));
        });
}
