namespace EscalaAvulsos.Api.Hospedagem;

/// <summary>
/// A rotina do porto, da seção <c>Rotina</c> (ADR-0027): se o servidor abre
/// sozinho as escalações dos próximos dias e faz a escala quando a
/// habilitação fecha, quantos dias à frente, e de quanto em quanto tempo
/// confere.
/// </summary>
/// <remarks>
/// Desligada por padrão: nos testes, quem abre e escala é o teste, na hora
/// que ele escolhe. O compose e o ambiente de desenvolvimento a ligam.
/// </remarks>
public sealed record ConfiguracaoDaRotina(bool Ligada, int DiasAFrente, TimeSpan Intervalo)
{
    public static ConfiguracaoDaRotina Padrao { get; } = new(false, 2, TimeSpan.FromMinutes(1));

    public static ConfiguracaoDaRotina Ler(IConfigurationSection secao)
    {
        ArgumentNullException.ThrowIfNull(secao);

        var lida = new ConfiguracaoDaRotina(
            secao.GetValue("Ligada", Padrao.Ligada),
            secao.GetValue("DiasAFrente", Padrao.DiasAFrente),
            secao.GetValue("Intervalo", Padrao.Intervalo));

        if (lida.DiasAFrente is < 0 or > 14 || lida.Intervalo <= TimeSpan.Zero)
        {
            throw new InvalidOperationException($"A configuração {secao.Path} não serve: de 0 a 14 dias à frente, e um intervalo positivo.");
        }

        return lida;
    }
}
