using EscalaAvulsos.Api.Hospedagem;
using EscalaAvulsos.Api.Operacao;
using EscalaAvulsos.Api.Recursos.Escalas;
using EscalaAvulsos.Dominio.Comum;
using EscalaAvulsos.Dominio.Escalacoes;
using EscalaAvulsos.Dominio.Periodos;
using EscalaAvulsos.Infraestrutura.Persistencia;
using EscalaAvulsos.Infraestrutura.Persistencia.Repositorios;

namespace EscalaAvulsos.Api.Rotina;

/// <summary>O que uma volta da rotina fez: quantas escalações abriu e quantas escalas fez.</summary>
public sealed record VoltaDaRotina(int Abertas, int Escaladas);

/// <summary>
/// O que o órgão gestor faz todo dia, sem ninguém precisar lembrar (ADR-0027):
/// abrir a escalação de cada período dos próximos dias, para cada categoria
/// que tem gente — e fazer a escala de cada uma quando a habilitação fecha.
/// </summary>
/// <remarks>
/// <para>
/// Abrir de novo a escalação que já existe não faz nada, e fazer de novo a
/// escala que já saiu é recusado pelo banco: dois servidores rodando a mesma
/// rotina não abrem nem escalam duas vezes.
/// </para>
/// <para>
/// As escalas saem na ordem dos períodos: a de cada uma parte do rodízio
/// em que a anterior parou.
/// </para>
/// </remarks>
public sealed partial class RotinaDoPorto(
    IServiceScopeFactory escopos,
    ConfiguracaoDaRotina configuracao,
    ConfiguracaoDoPorto porto,
    TimeProvider relogio,
    ILogger<RotinaDoPorto> registro)
{
    /// <summary>Até onde olhar as escalações que esperam a escala: o fechamento de qualquer uma que começa dentro de um dia.</summary>
    private static readonly TimeSpan Horizonte = TimeSpan.FromDays(1);

    public async Task<VoltaDaRotina> Girar(CancellationToken cancelamento = default)
    {
        using var volta = TelemetriaDaEscala.Fonte.StartActivity("girar a rotina do porto");

        var abertas = await AbrirAsEscalacoes(cancelamento);
        var escaladas = await EscalarAsQueFecharam(cancelamento);

        volta?.SetTag("escala.rotina.abertas", abertas);
        volta?.SetTag("escala.rotina.escaladas", escaladas);

        return new VoltaDaRotina(abertas, escaladas);
    }

    /// <summary>As escalações de cada período, de hoje até os dias à frente, que ainda não começaram — de cada categoria que tem trabalhador.</summary>
    /// <returns>Quantas abriu.</returns>
    public async Task<int> AbrirAsEscalacoes(CancellationToken cancelamento = default)
    {
        await using var escopo = escopos.CreateAsyncScope();
        var escalacoes = escopo.ServiceProvider.GetRequiredService<RepositorioDeEscalacoes>();
        var trabalhadores = escopo.ServiceProvider.GetRequiredService<RepositorioDeTrabalhadores>();
        var agora = relogio.GetUtcNow();
        var hoje = DateOnly.FromDateTime(HorarioDoPorto.Local(agora));
        var periodos = Enumerable.Range(0, configuracao.DiasAFrente + 1)
            .SelectMany(dias => Enum.GetValues<Turno>().Select(turno => Periodo.De(hoje.AddDays(dias), turno)))
            .Where(periodo => periodo.Inicio > agora)
            .ToList();

        if (periodos.Count == 0)
        {
            return 0;
        }

        var jaAbertas = (await escalacoes.QueComecamEntre(periodos[0].Inicio, periodos[^1].Fim, cancelamento))
            .Select(escalacao => (escalacao.Categoria, escalacao.Periodo))
            .ToHashSet();
        var abertas = 0;

        foreach (var categoria in await trabalhadores.CategoriasComTrabalhadores(cancelamento))
        {
            foreach (var periodo in periodos.Where(periodo => !jaAbertas.Contains((categoria, periodo))))
            {
                try
                {
                    await escalacoes.Adicionar(new Escalacao(categoria, periodo, porto.Calendario), cancelamento);
                    abertas++;
                }
                catch (AgregadoJaExiste)
                {
                    // Outro servidor abriu no meio: vale a dele.
                }
            }
        }

        return abertas;
    }

    /// <summary>A escala de cada escalação cuja habilitação fechou e cujo período ainda não começou, na ordem dos períodos.</summary>
    /// <returns>Quantas escalas fez.</returns>
    public async Task<int> EscalarAsQueFecharam(CancellationToken cancelamento = default)
    {
        IReadOnlyList<Escalacao> fechadas;
        var agora = relogio.GetUtcNow();

        await using (var leitura = escopos.CreateAsyncScope())
        {
            fechadas = [.. (await leitura.ServiceProvider.GetRequiredService<RepositorioDeEscalacoes>().SemEscalaQueComecamEntre(agora, agora + Horizonte, cancelamento))
                .Where(escalacao => escalacao.FechamentoDaHabilitacao <= agora && agora < escalacao.Periodo.Inicio)];
        }

        var escaladas = 0;

        foreach (var escalacao in fechadas)
        {
            // Cada escala no seu escopo, como cada pedido no seu: o que uma gravou não fica no contexto da outra.
            await using var escopo = escopos.CreateAsyncScope();

            try
            {
                await escopo.ServiceProvider.GetRequiredService<FeituraDaEscala>().Fazer(escalacao.Categoria, escalacao.Periodo, cancelamento);
                escaladas++;
            }
            catch (AgregadoJaExiste)
            {
                // Outro servidor — ou o escalador, pela API — fez no meio.
            }
            catch (ExcecaoDeDominio erro)
            {
                EscalaRecusada(erro, escalacao.ToString());
            }
        }

        return escaladas;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "A rotina não conseguiu fazer a {Escalacao}; tenta de novo na próxima volta.")]
    private partial void EscalaRecusada(Exception erro, string escalacao);
}

/// <summary>A rotina girando sozinha, a cada intervalo.</summary>
internal sealed partial class RotinaDoPortoSozinha(
    RotinaDoPorto rotina,
    ConfiguracaoDaRotina configuracao,
    VoltasDosLacos voltas,
    ILogger<RotinaDoPortoSozinha> registro) : BackgroundService
{
    /// <summary>O nome deste laço na saúde (ADR-0022).</summary>
    public const string Laco = "rotina do porto";

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await rotina.Girar(stoppingToken);
            }
            catch (Exception erro) when (erro is not OperationCanceledException)
            {
                VoltaFalhou(erro);
            }

            voltas.Girou(Laco);

            try
            {
                await Task.Delay(configuracao.Intervalo, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "A volta da rotina do porto falhou; tenta de novo na próxima.")]
    private partial void VoltaFalhou(Exception erro);
}
