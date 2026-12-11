using EscalaAvulsos.Api.Hospedagem;
using EscalaAvulsos.Api.Http;
using EscalaAvulsos.Api.Recursos.Escalacoes;
using EscalaAvulsos.Api.Seguranca;
using EscalaAvulsos.Dominio.Escalacoes;
using EscalaAvulsos.Dominio.Requisicoes;
using EscalaAvulsos.Dominio.Trabalhadores;
using EscalaAvulsos.Infraestrutura.Persistencia.Repositorios;
using Microsoft.AspNetCore.Http.HttpResults;

namespace EscalaAvulsos.Api.Recursos.Eu;

/// <summary>
/// O trabalhador se habilitando para a escala de um período, na categoria
/// dele: achar as escalas abertas, com os navios e as vagas de cada função,
/// ver a janela e as funções que pode escolher, habilitar-se, trocar,
/// desistir — e a prévia, que diz se a vez dele chegaria se a escala fosse
/// feita agora. Sem versão, e sem "tente de novo" (ADR-0015, ADR-0017,
/// ADR-0026).
/// </summary>
public sealed class RecursoDasMinhasHabilitacoes : IRecursoDaApi
{
    private const string SoDeQuemPede =
        "A habilitação é só de quem pede: se outro trabalhador se habilitou no meio, o servidor lê a escalação de novo e refaz — a vez é pela matrícula, e não pela ordem de chegada.";

    public void Mapear(IEndpointRouteBuilder api)
    {
        var minhas = api.MapGroup("/eu/habilitacoes").WithTags("Eu").RequireAuthorization(Politicas.Trabalhador);
        minhas.MapGet("/", Listar);

        var minha = minhas.MapGroup("/{dia}/{turno}");
        minha.MapGet("/", Obter);
        minha.MapPut("/", Habilitar).DispensandoAVersaoLida(SoDeQuemPede);
        minha.MapDelete("/", Desistir).DispensandoAVersaoLida(SoDeQuemPede);
    }

    /// <summary>
    /// As escalas abertas da categoria dele cujo período ainda não começou,
    /// na ordem dos períodos, cada uma com os navios e as vagas: a tela
    /// "escalas abertas" sem que ele precise saber o dia e o turno de cor.
    /// </summary>
    private static async Task<Ok<IReadOnlyList<MinhaHabilitacaoResposta>>> Listar(
        RepositorioDeTrabalhadores trabalhadores,
        RepositorioDeEscalacoes escalacoes,
        RepositorioDeRequisicoes requisicoes,
        RepositorioDeEscalas escalas,
        ConfiguracaoDoPorto porto,
        TimeProvider relogio,
        HttpContext http,
        CancellationToken cancelamento)
    {
        var trabalhador = await Quem(trabalhadores, http, cancelamento);
        var agora = relogio.GetUtcNow();
        var abertas = await escalacoes.DaCategoriaQueComecamDepoisDe(trabalhador.Categoria, agora, cancelamento);

        if (abertas.Count == 0)
        {
            return TypedResults.Ok<IReadOnlyList<MinhaHabilitacaoResposta>>([]);
        }

        var pedidas = (await requisicoes.DaCategoriaQueComecamDepoisDe(trabalhador.Categoria, agora, cancelamento)).ToLookup(requisicao => requisicao.Periodo);
        var semEscala = (await escalacoes.SemEscalaQueComecamEntre(abertas[0].Periodo.Inicio, abertas[^1].Periodo.Fim, cancelamento))
            .Select(escalacao => escalacao.Id)
            .ToHashSet();
        var leitura = new LeituraDaPrevia(trabalhadores, escalas, porto, agora);
        var respostas = new List<MinhaHabilitacaoResposta>(abertas.Count);

        foreach (var escalacao in abertas)
        {
            var doPeriodo = pedidas[escalacao.Periodo].ToList();
            var feita = !semEscala.Contains(escalacao.Id);
            var previa = feita ? null : await leitura.Para(escalacao, trabalhador, doPeriodo, cancelamento);

            respostas.Add(MinhaHabilitacaoResposta.De(escalacao, trabalhador, agora, doPeriodo, feita, previa));
        }

        return TypedResults.Ok<IReadOnlyList<MinhaHabilitacaoResposta>>(respostas);
    }

    private static async Task<Ok<MinhaHabilitacaoResposta>> Obter(
        string dia,
        string turno,
        RepositorioDeTrabalhadores trabalhadores,
        RepositorioDeEscalacoes escalacoes,
        RepositorioDeRequisicoes requisicoes,
        RepositorioDeEscalas escalas,
        ConfiguracaoDoPorto porto,
        TimeProvider relogio,
        HttpContext http,
        CancellationToken cancelamento)
    {
        var trabalhador = await Quem(trabalhadores, http, cancelamento);
        var lida = await LeituraDaEscalacao.Ler(escalacoes, trabalhador.Categoria, TextosDoPedido.ComoPeriodo(dia, turno), cancelamento);

        return TypedResults.Ok(await Responder(lida.Agregado, trabalhador, trabalhadores, requisicoes, escalas, porto, relogio.GetUtcNow(), cancelamento));
    }

    private static async Task<Ok<MinhaHabilitacaoResposta>> Habilitar(
        string dia,
        string turno,
        PedidoDeHabilitacao pedido,
        RepositorioDeTrabalhadores trabalhadores,
        RepositorioDeEscalacoes escalacoes,
        RepositorioDeRequisicoes requisicoes,
        RepositorioDeEscalas escalas,
        ConfiguracaoDoPorto porto,
        TimeProvider relogio,
        HttpContext http,
        CancellationToken cancelamento)
    {
        var trabalhador = await Quem(trabalhadores, http, cancelamento);
        var periodo = TextosDoPedido.ComoPeriodo(dia, turno);
        var funcoes = pedido.Funcoes.Select(funcao => new Funcao(trabalhador.Categoria, funcao)).ToList();

        var escalacao = await Repeticao.AteGravar(async () =>
        {
            var lida = await LeituraDaEscalacao.Ler(escalacoes, trabalhador.Categoria, periodo, cancelamento);
            lida.Agregado.Habilitar(trabalhador, funcoes, relogio.GetUtcNow());
            await escalacoes.Atualizar(lida.Agregado, lida.Versao, cancelamento);

            return lida.Agregado;
        });

        return TypedResults.Ok(await Responder(escalacao, trabalhador, trabalhadores, requisicoes, escalas, porto, relogio.GetUtcNow(), cancelamento));
    }

    private static async Task<Ok<MinhaHabilitacaoResposta>> Desistir(
        string dia,
        string turno,
        RepositorioDeTrabalhadores trabalhadores,
        RepositorioDeEscalacoes escalacoes,
        RepositorioDeRequisicoes requisicoes,
        RepositorioDeEscalas escalas,
        ConfiguracaoDoPorto porto,
        TimeProvider relogio,
        HttpContext http,
        CancellationToken cancelamento)
    {
        var trabalhador = await Quem(trabalhadores, http, cancelamento);
        var periodo = TextosDoPedido.ComoPeriodo(dia, turno);

        var escalacao = await Repeticao.AteGravar(async () =>
        {
            var lida = await LeituraDaEscalacao.Ler(escalacoes, trabalhador.Categoria, periodo, cancelamento);
            lida.Agregado.Desistir(trabalhador, relogio.GetUtcNow());
            await escalacoes.Atualizar(lida.Agregado, lida.Versao, cancelamento);

            return lida.Agregado;
        });

        return TypedResults.Ok(await Responder(escalacao, trabalhador, trabalhadores, requisicoes, escalas, porto, relogio.GetUtcNow(), cancelamento));
    }

    /// <summary>A resposta de uma escalação só: as requisições do período, se a escala saiu e a prévia.</summary>
    private static async Task<MinhaHabilitacaoResposta> Responder(
        Escalacao escalacao,
        Trabalhador trabalhador,
        RepositorioDeTrabalhadores trabalhadores,
        RepositorioDeRequisicoes requisicoes,
        RepositorioDeEscalas escalas,
        ConfiguracaoDoPorto porto,
        DateTimeOffset agora,
        CancellationToken cancelamento)
    {
        var doPeriodo = await requisicoes.DoPeriodo(escalacao.Categoria, escalacao.Periodo, cancelamento);
        var feita = await escalas.DaEscalacao(escalacao.Id, cancelamento) is not null;
        var previa = feita ? null : await new LeituraDaPrevia(trabalhadores, escalas, porto, agora).Para(escalacao, trabalhador, doPeriodo, cancelamento);

        return MinhaHabilitacaoResposta.De(escalacao, trabalhador, agora, doPeriodo, feita, previa);
    }

    private static async Task<Trabalhador> Quem(RepositorioDeTrabalhadores trabalhadores, HttpContext http, CancellationToken cancelamento) =>
        (await Leituras.Trabalhador(trabalhadores, QuemPede.Matricula(http.User), cancelamento)).Agregado;

    /// <summary>
    /// O que a prévia lê — os habilitados, as jornadas deles e o rodízio da
    /// categoria —, só para quem está habilitado: quem não está não aparece
    /// na escala, nem na de verdade. O rodízio é lido uma vez por pedido.
    /// </summary>
    private sealed class LeituraDaPrevia(RepositorioDeTrabalhadores trabalhadores, RepositorioDeEscalas escalas, ConfiguracaoDoPorto porto, DateTimeOffset agora)
    {
        private Rodizio? _rodizio;

        public async Task<PreviaDaEscala?> Para(Escalacao escalacao, Trabalhador trabalhador, IReadOnlyCollection<Requisicao> requisicoes, CancellationToken cancelamento)
        {
            if (escalacao.HabilitacaoDe(trabalhador.Id) is null)
            {
                return null;
            }

            var habilitados = await trabalhadores.Obter(escalacao.Habilitacoes.Select(habilitacao => habilitacao.Trabalhador), cancelamento);
            var jornadas = await escalas.JornadasPerto(habilitados.Select(habilitado => habilitado.Id), escalacao.Periodo, porto.Descanso, cancelamento);
            _rodizio ??= (await escalas.RodizioDa(escalacao.Categoria, cancelamento)).Agregado;

            return Escalador.Previa(escalacao, requisicoes, habilitados, jornadas, _rodizio, porto.Descanso, agora);
        }
    }
}
