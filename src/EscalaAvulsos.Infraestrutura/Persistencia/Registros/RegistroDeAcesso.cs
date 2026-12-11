using EscalaAvulsos.Dominio.Acessos;
using EscalaAvulsos.Dominio.Identificacao;

namespace EscalaAvulsos.Infraestrutura.Persistencia.Registros;

/// <summary>
/// O acesso de uma pessoa, em colunas: o login, quem ela é e a senha
/// guardada — só o resumo, nunca a senha (ADR-0025). A versão protege a
/// conta das senhas erradas de duas tentativas ao mesmo tempo.
/// </summary>
internal sealed class RegistroDeAcesso
{
    public Guid Id { get; set; }

    public string Login { get; set; } = string.Empty;

    public string Papel { get; set; } = string.Empty;

    public string Nome { get; set; } = string.Empty;

    public int? Matricula { get; set; }

    /// <summary>Só os dígitos.</summary>
    public string? Cnpj { get; set; }

    public string Senha { get; set; } = string.Empty;

    public int FalhasSeguidas { get; set; }

    public DateTimeOffset? BloqueadoAte { get; set; }

    public DateTimeOffset CriadoEm { get; set; }

    public DateTimeOffset SenhaTrocadaEm { get; set; }

    public DateTimeOffset? UltimaEntradaEm { get; set; }

    public int Versao { get; set; }

    public static RegistroDeAcesso De(Acesso acesso, int versao) => new()
    {
        Id = acesso.Id.Valor,
        Login = acesso.Login,
        Papel = acesso.Papel.ToString(),
        Nome = acesso.Nome,
        Matricula = acesso.Matricula?.Numero,
        Cnpj = acesso.Cnpj?.Numero,
        Senha = acesso.Senha.Texto,
        FalhasSeguidas = acesso.FalhasSeguidas,
        BloqueadoAte = acesso.BloqueadoAte?.ToUniversalTime(),
        CriadoEm = acesso.CriadoEm.ToUniversalTime(),
        SenhaTrocadaEm = acesso.SenhaTrocadaEm.ToUniversalTime(),
        UltimaEntradaEm = acesso.UltimaEntradaEm?.ToUniversalTime(),
        Versao = versao,
    };

    /// <summary>Refaz o acesso pelas regras do domínio; o que não confere vira <see cref="DocumentoInvalido"/>.</summary>
    public Acesso ParaAcesso()
    {
        try
        {
            return Acesso.Remontar(
                new AcessoId(Id),
                Login,
                Enum.Parse<PapelDoAcesso>(Papel),
                Nome,
                Matricula is { } numero ? Dominio.Identificacao.Matricula.De(numero) : null,
                Cnpj is { } cnpj ? Dominio.Identificacao.Cnpj.De(cnpj) : null,
                SenhaGuardada.Ler(Senha),
                FalhasSeguidas,
                BloqueadoAte,
                CriadoEm,
                SenhaTrocadaEm,
                UltimaEntradaEm);
        }
        catch (Exception erro) when (erro is Dominio.Comum.ExcecaoDeDominio or ArgumentException)
        {
            throw new DocumentoInvalido($"O acesso {Id} não se lê: {erro.Message}", erro);
        }
    }
}
