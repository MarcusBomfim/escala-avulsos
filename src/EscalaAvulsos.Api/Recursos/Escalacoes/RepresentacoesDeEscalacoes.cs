using EscalaAvulsos.Api.Recursos.Escalas;
using EscalaAvulsos.Api.Recursos.Requisicoes;
using EscalaAvulsos.Dominio.Escalacoes;
using EscalaAvulsos.Dominio.Periodos;
using EscalaAvulsos.Dominio.Requisicoes;
using EscalaAvulsos.Dominio.Trabalhadores;
using EscalaAvulsos.Infraestrutura.Persistencia;
using EscalaAvulsos.Infraestrutura.Persistencia.Repositorios;

namespace EscalaAvulsos.Api.Recursos.Escalacoes;

/// <summary>A escalação como o órgão gestor a vê: o calendário dela, e quem se habilitou, em que funções, na ordem das matrículas.</summary>
public sealed record EscalacaoResposta(
    Categoria Categoria,
    PeriodoResposta Periodo,
    DateTimeOffset PrazoDasRequisicoes,
    DateTimeOffset AberturaDaHabilitacao,
    DateTimeOffset FechamentoDaHabilitacao,
    IReadOnlyList<HabilitacaoResposta> Habilitacoes)
{
    public static EscalacaoResposta De(Escalacao escalacao)
    {
        ArgumentNullException.ThrowIfNull(escalacao);

        return new(
            escalacao.Categoria,
            PeriodoResposta.De(escalacao.Periodo),
            escalacao.PrazoDasRequisicoes,
            escalacao.AberturaDaHabilitacao,
            escalacao.FechamentoDaHabilitacao,
            [.. escalacao.Habilitacoes.Select(habilitacao => new HabilitacaoResposta(
                habilitacao.Matricula.Numero,
                [.. habilitacao.Funcoes.Select(funcao => funcao.Nome)],
                habilitacao.Em))]);
    }
}

public sealed record HabilitacaoResposta(int Matricula, IReadOnlyList<string> Funcoes, DateTimeOffset Em);

/// <summary>As funções em que o trabalhador quer concorrer, pelo nome.</summary>
public sealed record PedidoDeHabilitacao(IReadOnlyList<string> Funcoes);

/// <summary>
/// A habilitação de quem pede, numa escalação: se ele está habilitado, em que
/// funções, quando a janela abre e fecha, e as funções que ele pode escolher
/// — o que o aplicativo mostra antes e depois de ele se habilitar.
/// </summary>
public sealed record MinhaHabilitacaoResposta(
    PeriodoResposta Periodo,
    DateTimeOffset AbreEm,
    DateTimeOffset FechaEm,
    bool JanelaAberta,
    bool Habilitado,
    IReadOnlyList<string> Funcoes,
    DateTimeOffset? Em,
    IReadOnlyList<OpcaoDeFuncao> Opcoes,
    IReadOnlyList<NavioDaEscalaResposta> Navios,
    IReadOnlyList<VagasDaFuncaoResposta> Vagas,
    int Habilitados,
    bool EscalaFeita,
    PreviaResposta? Previa)
{
    /// <param name="requisicoes">As requisições da categoria para o período: as abertas viram os navios e as vagas.</param>
    /// <param name="escalaFeita">Se a escala do período já saiu: aí a prévia não vale mais, e a resposta está em "minha escala".</param>
    /// <param name="previa">A escala como sairia agora, se ele está habilitado e a escala ainda não saiu.</param>
    public static MinhaHabilitacaoResposta De(
        Escalacao escalacao,
        Trabalhador trabalhador,
        DateTimeOffset agora,
        IReadOnlyCollection<Requisicao> requisicoes,
        bool escalaFeita,
        PreviaDaEscala? previa)
    {
        ArgumentNullException.ThrowIfNull(escalacao);
        ArgumentNullException.ThrowIfNull(trabalhador);
        ArgumentNullException.ThrowIfNull(requisicoes);

        var habilitacao = escalacao.HabilitacaoDe(trabalhador.Id);
        var abertas = requisicoes.Where(requisicao => requisicao.Situacao == SituacaoDaRequisicao.Aberta).ToList();
        var situacao = previa?.SituacaoDe(trabalhador.Matricula);

        return new(
            PeriodoResposta.De(escalacao.Periodo),
            escalacao.AberturaDaHabilitacao,
            escalacao.FechamentoDaHabilitacao,
            escalacao.HabilitacaoAbertaEm(agora),
            habilitacao is not null,
            [.. habilitacao?.Funcoes.Select(funcao => funcao.Nome) ?? []],
            habilitacao?.Em,
            [.. trabalhador.Qualificacoes.Select(qualificacao => OpcaoDeFuncao.De(trabalhador.AptidaoPara(qualificacao.Funcao, escalacao.Periodo)))],
            [.. abertas.Select(NavioDaEscalaResposta.De)],
            [.. abertas
                .SelectMany(requisicao => requisicao.VagasPorFuncao)
                .GroupBy(vagas => vagas.Funcao)
                .Select(grupo => new VagasDaFuncaoResposta(
                    grupo.Key.Nome,
                    grupo.Sum(vagas => vagas.Quantidade),
                    escalacao.Habilitacoes.Count(outra => outra.Funcoes.Contains(grupo.Key))))],
            escalacao.Habilitacoes.Count,
            escalaFeita,
            situacao is null ? null : new PreviaResposta(previa!.Em, situacao.Escalado, SituacaoResposta.De(situacao)));
    }
}

/// <summary>Um navio pedindo gente na escala: onde, de quem, e os ternos com as vagas de cada função.</summary>
public sealed record NavioDaEscalaResposta(
    NavioResposta Navio,
    LocalResposta Local,
    OperadorResposta Operador,
    IReadOnlyList<TernoResposta> Ternos,
    int TotalDeVagas)
{
    public static NavioDaEscalaResposta De(Requisicao requisicao)
    {
        ArgumentNullException.ThrowIfNull(requisicao);

        var completa = RequisicaoResposta.De(requisicao);

        return new(completa.Navio, completa.Local, completa.Operador, completa.Ternos, completa.TotalDeVagas);
    }
}

/// <summary>As vagas de uma função no período, somados os navios, e quantos se habilitaram nela até agora.</summary>
public sealed record VagasDaFuncaoResposta(string Funcao, int Vagas, int Habilitados);

/// <summary>
/// A escala como sairia agora para quem pede (ADR-0026): se ele entraria, e a
/// situação dele, com a vaga ou os motivos — como a escala de verdade diria.
/// Vale para o instante <c>Em</c>: até a habilitação fechar, muda.
/// </summary>
public sealed record PreviaResposta(DateTimeOffset Em, bool Entraria, SituacaoResposta Situacao);

/// <summary>
/// Uma função em que o trabalhador é qualificado, e se ele pode exercê-la no
/// período — e, se não pode, os motivos, sem sujeito, como o domínio os diz:
/// "o exame médico (ASO) vale só até 30/11/2026" (ADR-0003). É o "não" com
/// o motivo antes de ele tentar.
/// </summary>
public sealed record OpcaoDeFuncao(string Funcao, bool Pode, IReadOnlyList<string> Motivos)
{
    public static OpcaoDeFuncao De(Aptidao aptidao)
    {
        ArgumentNullException.ThrowIfNull(aptidao);

        return new(aptidao.Funcao.Nome, aptidao.Apto, [.. aptidao.Motivos.Select(motivo => motivo.Descricao)]);
    }
}

/// <summary>Ler a escalação de uma categoria num período — ou 404, dizendo que ela ainda não foi aberta.</summary>
internal static class LeituraDaEscalacao
{
    public static async Task<Versionado<Escalacao>> Ler(
        RepositorioDeEscalacoes repositorio,
        Categoria categoria,
        Periodo periodo,
        CancellationToken cancelamento) =>
        await repositorio.Da(categoria, periodo, cancelamento)
        ?? throw new AgregadoNaoEncontrado($"A escala {categoria.ComDe} de {periodo}, ainda não foi aberta.");
}
