using EscalaAvulsos.Dominio.Comum;

namespace EscalaAvulsos.Dominio.Acessos;

/// <summary>
/// O que uma senha nova precisa ter: de 6 a 64 letras, números ou símbolos,
/// e não ser fácil de adivinhar (ADR-0025).
/// </summary>
/// <remarks>
/// <para>
/// Sem exigir maiúscula, número e símbolo ao mesmo tempo: quem tem mais
/// idade anota a senha difícil num papel, ou desiste. Seis números servem,
/// como a senha do cartão do banco — o que protege é o bloqueio depois de
/// cinco erros, e não a mistura de caracteres.
/// </para>
/// <para>
/// O que se adivinha na primeira tentativa é recusado: o mesmo dígito
/// repetido, a sequência (123456, 654321, abcdef) e a própria matrícula ou o
/// CPF.
/// </para>
/// </remarks>
public static class RegraDaSenha
{
    public const int TamanhoMinimo = 6;

    public const int TamanhoMaximo = 64;

    /// <summary>O problema da senha, numa frase para quem a escolheu — ou nada, se ela serve.</summary>
    /// <param name="faceis">O que a pessoa tem de público e não pode ser a senha: a matrícula, o CPF, o login.</param>
    public static string? Problema(string? senha, IEnumerable<string> faceis)
    {
        ArgumentNullException.ThrowIfNull(faceis);

        if (string.IsNullOrEmpty(senha) || senha.Length < TamanhoMinimo)
        {
            return $"A senha precisa ter pelo menos {TamanhoMinimo} letras ou números.";
        }

        if (senha.Length > TamanhoMaximo)
        {
            return $"A senha pode ter no máximo {TamanhoMaximo} letras ou números.";
        }

        if (senha.Trim().Length != senha.Length)
        {
            return "A senha não pode começar nem terminar com espaço.";
        }

        if (senha.All(caractere => caractere == senha[0]))
        {
            return "A senha não pode ser o mesmo número ou a mesma letra repetidos: é a primeira que alguém tentaria.";
        }

        if (EmSequencia(senha))
        {
            return "A senha não pode ser uma sequência, como 123456 ou 654321: é a primeira que alguém tentaria.";
        }

        if (faceis.Any(facil => !string.IsNullOrEmpty(facil) && string.Equals(senha, facil, StringComparison.OrdinalIgnoreCase)))
        {
            return "A senha não pode ser a sua matrícula nem o seu CPF: outras pessoas sabem esses números.";
        }

        return null;
    }

    /// <summary>Recusa a senha que não serve, com o motivo.</summary>
    public static void Exigir(string? senha, IEnumerable<string> faceis)
    {
        if (Problema(senha, faceis) is { } problema)
        {
            throw new ExcecaoDeDominio(problema);
        }
    }

    private static bool EmSequencia(string senha)
    {
        var minuscula = senha.ToLowerInvariant();
        var passo = minuscula[1] - minuscula[0];

        return passo is 1 or -1 && minuscula.Zip(minuscula.Skip(1)).All(par => par.Second - par.First == passo);
    }
}
