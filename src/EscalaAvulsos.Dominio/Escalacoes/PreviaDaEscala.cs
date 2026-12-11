using EscalaAvulsos.Dominio.Identificacao;
using EscalaAvulsos.Dominio.Periodos;

namespace EscalaAvulsos.Dominio.Escalacoes;

/// <summary>
/// A escala de um período como sairia agora, sem valer como escala: quem
/// entraria, em que vaga, e por que os outros ficariam de fora (ADR-0026).
/// </summary>
public sealed class PreviaDaEscala
{
    internal PreviaDaEscala(
        Periodo periodo,
        DateTimeOffset em,
        IReadOnlyList<SituacaoNaEscala> situacoes,
        IReadOnlyList<VagaNaoPreenchida> vagasNaoPreenchidas,
        int vagasPedidas)
    {
        Periodo = periodo;
        Em = em;
        Situacoes = situacoes;
        VagasNaoPreenchidas = vagasNaoPreenchidas;
        VagasPedidas = vagasPedidas;
    }

    public Periodo Periodo { get; }

    /// <summary>Quando a prévia foi feita: vale para os habilitados e as requisições daquele instante.</summary>
    public DateTimeOffset Em { get; }

    public IReadOnlyList<SituacaoNaEscala> Situacoes { get; }

    public IReadOnlyList<VagaNaoPreenchida> VagasNaoPreenchidas { get; }

    public int VagasPedidas { get; }

    /// <summary>Como o habilitado da matrícula ficaria; nula, se ele não está habilitado.</summary>
    public SituacaoNaEscala? SituacaoDe(Matricula matricula) => Situacoes.SingleOrDefault(situacao => situacao.Matricula == matricula);
}
