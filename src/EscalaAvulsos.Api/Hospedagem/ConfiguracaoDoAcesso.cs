namespace EscalaAvulsos.Api.Hospedagem;

/// <summary>
/// A entrada pela senha, da seção <c>Acesso</c> (ADR-0025): quanto tempo vale
/// o acesso emitido, quantas tentativas de entrar cada endereço faz por
/// minuto, e as redes do proxy em que a API confia para dizer o endereço de
/// quem pede — atrás do nginx, a conexão vem toda do mesmo endereço.
/// </summary>
/// <remarks>
/// O trabalhador fica com o acesso por trinta dias: o celular é dele, e quem
/// tem mais idade não deveria digitar a senha a cada vez que abre a escala
/// (ADR-0017). O escalador e o operador, num computador do escritório, por
/// doze horas — um turno e mais um pouco.
/// </remarks>
public sealed record ConfiguracaoDoAcesso(TimeSpan ValidadeDoTrabalhador, TimeSpan ValidadeDoQuadro, int TentativasPorMinuto, IReadOnlyList<System.Net.IPNetwork> RedesDoProxy)
{
    public static ConfiguracaoDoAcesso Padrao { get; } = new(TimeSpan.FromDays(30), TimeSpan.FromHours(12), 20, []);

    public static ConfiguracaoDoAcesso Ler(IConfigurationSection secao)
    {
        ArgumentNullException.ThrowIfNull(secao);

        var lida = new ConfiguracaoDoAcesso(
            secao.GetValue("ValidadeDoTrabalhador", Padrao.ValidadeDoTrabalhador),
            secao.GetValue("ValidadeDoQuadro", Padrao.ValidadeDoQuadro),
            secao.GetValue("TentativasPorMinuto", Padrao.TentativasPorMinuto),
            [.. (secao.GetSection("RedesDoProxy").Get<string[]>() ?? []).Select(rede => System.Net.IPNetwork.Parse(rede))]);

        if (lida.ValidadeDoTrabalhador <= TimeSpan.Zero || lida.ValidadeDoQuadro <= TimeSpan.Zero || lida.TentativasPorMinuto < 1)
        {
            throw new InvalidOperationException($"A configuração {secao.Path} não serve: as validades são positivas, e cabe ao menos uma tentativa por minuto.");
        }

        return lida;
    }
}
