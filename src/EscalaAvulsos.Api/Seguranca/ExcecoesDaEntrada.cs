namespace EscalaAvulsos.Api.Seguranca;

/// <summary>A matrícula, ou o login, e a senha não conferem — sem dizer qual dos dois errou.</summary>
public sealed class SenhaNaoConfere : Exception
{
    public SenhaNaoConfere()
    {
    }

    public SenhaNaoConfere(string message)
        : base(message)
    {
    }

    public SenhaNaoConfere(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

/// <summary>O acesso está bloqueado pelas senhas erradas, até um instante.</summary>
public sealed class AcessoBloqueado : Exception
{
    public AcessoBloqueado()
    {
    }

    public AcessoBloqueado(string message)
        : base(message)
    {
    }

    public AcessoBloqueado(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    public AcessoBloqueado(string message, DateTimeOffset ate)
        : base(message) => Ate = ate;

    public DateTimeOffset? Ate { get; }
}

/// <summary>A API não tem uma chave simétrica para assinar o acesso: quem emite é um provedor de identidade de fora.</summary>
public sealed class EntradaPorSenhaDesligada : Exception
{
    public EntradaPorSenhaDesligada()
    {
    }

    public EntradaPorSenhaDesligada(string message)
        : base(message)
    {
    }

    public EntradaPorSenhaDesligada(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
