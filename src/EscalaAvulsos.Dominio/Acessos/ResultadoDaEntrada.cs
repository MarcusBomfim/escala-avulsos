using EscalaAvulsos.Dominio.Comum;

namespace EscalaAvulsos.Dominio.Acessos;

/// <summary>
/// Como foi a tentativa de entrar: entrou; ou a senha não conferiu, e quantas
/// tentativas restam antes do bloqueio; ou o acesso está bloqueado, até
/// quando.
/// </summary>
public sealed record ResultadoDaEntrada
{
    private ResultadoDaEntrada(bool entrou, int tentativasRestantes, DateTimeOffset? bloqueadoAte)
    {
        Entrou = entrou;
        TentativasRestantes = tentativasRestantes;
        BloqueadoAte = bloqueadoAte;
    }

    public bool Entrou { get; }

    /// <summary>Quantas senhas erradas ainda cabem antes do bloqueio; zero quando entrou ou quando bloqueou.</summary>
    public int TentativasRestantes { get; }

    /// <summary>Até quando o acesso fica bloqueado; nulo se não está.</summary>
    public DateTimeOffset? BloqueadoAte { get; }

    /// <summary>
    /// O que dizer a quem errou, depois de "a senha não confere": quantas
    /// tentativas restam, ou até que horas o acesso fica bloqueado. Vazio
    /// quando entrou.
    /// </summary>
    public string Aviso => (Entrou, BloqueadoAte, TentativasRestantes) switch
    {
        (true, _, _) => string.Empty,
        (_, { } ate, _) =>
            $"Foram {Acesso.TentativasAntesDoBloqueio} senhas erradas seguidas: o acesso fica bloqueado por {Acesso.TempoDoBloqueio.TotalMinutes:0} minutos. " +
            $"Tente de novo {FormatoBrasileiro.AHora(ate)}, com calma. Se esqueceu a senha, peça ao escalador para liberar um novo primeiro acesso.",
        (_, _, 1) => $"Atenção: mais uma senha errada e o acesso fica bloqueado por {Acesso.TempoDoBloqueio.TotalMinutes:0} minutos.",
        _ => $"Restam {TentativasRestantes} tentativas antes de o acesso ficar bloqueado por {Acesso.TempoDoBloqueio.TotalMinutes:0} minutos.",
    };

    internal static ResultadoDaEntrada Certa { get; } = new(true, 0, null);

    internal static ResultadoDaEntrada Errada(int restantes) => new(false, restantes, null);

    internal static ResultadoDaEntrada Bloqueado(DateTimeOffset ate) => new(false, 0, ate);
}
