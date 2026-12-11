using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using EscalaAvulsos.Dominio.Comum;

namespace EscalaAvulsos.Dominio.Acessos;

/// <summary>
/// A senha como fica guardada: nunca ela mesma, só o resumo dela pelo
/// PBKDF2 com SHA-512, um sal aleatório e o número de voltas — tudo num
/// texto só, <c>pbkdf2-sha512$210000$sal$resumo</c>, em base64 (ADR-0025).
/// </summary>
/// <remarks>
/// <para>
/// As voltas são as que a OWASP recomenda para o PBKDF2 com SHA-512. Elas
/// ficam no texto guardado: subir o número depois não invalida as senhas que
/// já existem, que continuam conferindo com as voltas com que foram feitas.
/// </para>
/// <para>
/// A comparação leva o mesmo tempo, acerte ou erre: quem mede a resposta não
/// descobre quantos bytes acertou.
/// </para>
/// </remarks>
public sealed record SenhaGuardada
{
    public const int Voltas = 210_000;

    private const string Algoritmo = "pbkdf2-sha512";

    private const int TamanhoDoSal = 16;

    private const int TamanhoDoResumo = 32;

    private SenhaGuardada(string texto) => Texto = texto;

    /// <summary>Como vai para o banco.</summary>
    public string Texto { get; }

    /// <summary>Guarda a senha com um sal novo.</summary>
    internal static SenhaGuardada De(string senha)
    {
        ArgumentNullException.ThrowIfNull(senha);

        var sal = RandomNumberGenerator.GetBytes(TamanhoDoSal);
        var resumo = Resumir(senha, sal, Voltas);

        return new SenhaGuardada(string.Join('$', Algoritmo, Voltas.ToString(CultureInfo.InvariantCulture), Convert.ToBase64String(sal), Convert.ToBase64String(resumo)));
    }

    /// <summary>A senha guardada, como volta do banco; recusada se o texto não tem o formato.</summary>
    public static SenhaGuardada Ler(string texto)
    {
        ArgumentNullException.ThrowIfNull(texto);

        _ = Partes(texto);

        return new SenhaGuardada(texto);
    }

    /// <summary>A senha digitada confere com a guardada.</summary>
    public bool Confere(string senha)
    {
        ArgumentNullException.ThrowIfNull(senha);

        var (voltas, sal, resumo) = Partes(Texto);

        return CryptographicOperations.FixedTimeEquals(Resumir(senha, sal, voltas), resumo);
    }

    /// <summary>Um resumo para gastar o mesmo tempo quando o acesso nem existe: quem tenta não descobre, pela demora, que errou o login.</summary>
    public static void GastarOTempoDeUmaConferencia(string senha) => _ = Resumir(senha ?? string.Empty, new byte[TamanhoDoSal], Voltas);

    public override string ToString() => "(senha guardada)";

    private static byte[] Resumir(string senha, byte[] sal, int voltas) =>
        Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(senha), sal, voltas, HashAlgorithmName.SHA512, TamanhoDoResumo);

    private static (int Voltas, byte[] Sal, byte[] Resumo) Partes(string texto)
    {
        var partes = texto.Split('$');

        try
        {
            if (partes is [Algoritmo, var voltas, var sal, var resumo]
                && int.TryParse(voltas, NumberStyles.None, CultureInfo.InvariantCulture, out var numero)
                && numero >= 1)
            {
                return (numero, Convert.FromBase64String(sal), Convert.FromBase64String(resumo));
            }
        }
        catch (FormatException)
        {
            // Cai no erro abaixo.
        }

        throw new ExcecaoDeDominio("A senha guardada não está no formato pbkdf2-sha512$voltas$sal$resumo.");
    }
}
