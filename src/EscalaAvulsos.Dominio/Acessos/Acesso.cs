using System.Text.RegularExpressions;
using EscalaAvulsos.Dominio.Comum;
using EscalaAvulsos.Dominio.Identificacao;
using EscalaAvulsos.Dominio.Requisicoes;
using EscalaAvulsos.Dominio.Trabalhadores;

namespace EscalaAvulsos.Dominio.Acessos;

/// <summary>
/// O acesso de uma pessoa ao sistema: o login, a senha guardada e quem ela é
/// — o trabalhador da matrícula, alguém do órgão gestor ou o operador do
/// CNPJ (ADR-0025).
/// </summary>
/// <remarks>
/// <para>
/// O trabalhador entra pela matrícula, que é como ele se identifica no porto.
/// O primeiro acesso confere o CPF do cadastro e já cria a senha: não há
/// senha provisória para chegar pelo correio nem para anotar.
/// </para>
/// <para>
/// Cinco senhas erradas seguidas bloqueiam o acesso por quinze minutos. Com
/// seis dígitos, são um milhão de senhas: quem tenta adivinhar leva anos, e
/// quem errou por engano espera um quarto de hora. Enquanto bloqueado, a
/// senha nem é conferida.
/// </para>
/// </remarks>
public sealed partial class Acesso
{
    public const int TentativasAntesDoBloqueio = 5;

    public const int TamanhoMaximoDoNome = 120;

    public static readonly TimeSpan TempoDoBloqueio = TimeSpan.FromMinutes(15);

    private Acesso(
        AcessoId id,
        string login,
        PapelDoAcesso papel,
        string nome,
        Matricula? matricula,
        Cnpj? cnpj,
        SenhaGuardada senha,
        DateTimeOffset criadoEm)
    {
        Id = id;
        Login = login;
        Papel = papel;
        Nome = nome;
        Matricula = matricula;
        Cnpj = cnpj;
        Senha = senha;
        CriadoEm = criadoEm;
        SenhaTrocadaEm = criadoEm;
    }

    public AcessoId Id { get; }

    /// <summary>Como a pessoa entra: a matrícula do trabalhador, ou o login de quem é do órgão gestor ou do operador.</summary>
    public string Login { get; }

    public PapelDoAcesso Papel { get; }

    public string Nome { get; }

    /// <summary>A matrícula, se é de um trabalhador.</summary>
    public Matricula? Matricula { get; }

    /// <summary>O CNPJ, se é de um operador portuário.</summary>
    public Cnpj? Cnpj { get; }

    public SenhaGuardada Senha { get; private set; }

    public int FalhasSeguidas { get; private set; }

    public DateTimeOffset? BloqueadoAte { get; private set; }

    public DateTimeOffset CriadoEm { get; }

    public DateTimeOffset SenhaTrocadaEm { get; private set; }

    public DateTimeOffset? UltimaEntradaEm { get; private set; }

    /// <summary>O operador portuário do acesso, se é de um.</summary>
    public OperadorPortuario? Operador => Cnpj is null ? null : new OperadorPortuario(Nome, Cnpj);

    /// <summary>
    /// O primeiro acesso do trabalhador: o CPF digitado tem de ser o do
    /// cadastro, e a inscrição não pode estar cancelada.
    /// </summary>
    public static Acesso DoTrabalhador(Trabalhador trabalhador, Cpf cpfInformado, string senha, DateTimeOffset em)
    {
        ArgumentNullException.ThrowIfNull(trabalhador);
        ArgumentNullException.ThrowIfNull(cpfInformado);

        if (cpfInformado != trabalhador.Cpf)
        {
            throw new ExcecaoDeDominio("A matrícula e o CPF não conferem com o cadastro. Confira os dois números.");
        }

        var hoje = DateOnly.FromDateTime(HorarioDoPorto.Local(em));

        if (trabalhador.Cancelamento is { } cancelamento && cancelamento.APartirDe <= hoje)
        {
            throw new ExcecaoDeDominio(
                $"A inscrição da matrícula {trabalhador.Matricula} está cancelada desde {FormatoBrasileiro.Data(cancelamento.APartirDe)}: o acesso não pode ser criado.");
        }

        RegraDaSenha.Exigir(senha, Faceis(trabalhador.Matricula.ToString(), trabalhador.Cpf));

        return new Acesso(
            AcessoId.Novo(),
            trabalhador.Matricula.ToString(),
            PapelDoAcesso.Trabalhador,
            trabalhador.Nome,
            trabalhador.Matricula,
            null,
            SenhaGuardada.De(senha),
            em);
    }

    /// <summary>O acesso de alguém do órgão gestor, que faz a escala.</summary>
    public static Acesso DoEscalador(string login, string nome, string senha, DateTimeOffset em)
    {
        var normal = LoginDoOrgaoOuDoOperador(login);
        var nomeLimpo = NomeExigido(nome);
        RegraDaSenha.Exigir(senha, Faceis(normal));

        return new Acesso(AcessoId.Novo(), normal, PapelDoAcesso.Escalador, nomeLimpo, null, null, SenhaGuardada.De(senha), em);
    }

    /// <summary>O acesso de um operador portuário, em nome do CNPJ dele.</summary>
    public static Acesso DoOperador(string login, OperadorPortuario operador, string senha, DateTimeOffset em)
    {
        ArgumentNullException.ThrowIfNull(operador);

        var normal = LoginDoOrgaoOuDoOperador(login);
        RegraDaSenha.Exigir(senha, Faceis(normal, cnpj: operador.Cnpj));

        return new Acesso(AcessoId.Novo(), normal, PapelDoAcesso.Operador, operador.Nome, null, operador.Cnpj, SenhaGuardada.De(senha), em);
    }

    /// <summary>O login como se procura: sem espaço nas pontas e em minúsculas — "Helena.Martins" é "helena.martins".</summary>
    public static string Normalizar(string login)
    {
        ArgumentNullException.ThrowIfNull(login);

        return login.Trim().ToLowerInvariant();
    }

    /// <summary>
    /// Confere a senha. Enquanto o acesso está bloqueado, nem confere. A
    /// quinta senha errada seguida bloqueia; a certa zera a conta.
    /// </summary>
    public ResultadoDaEntrada Entrar(string senha, DateTimeOffset em)
    {
        ArgumentNullException.ThrowIfNull(senha);

        if (BloqueadoAte is { } ate && em < ate)
        {
            return ResultadoDaEntrada.Bloqueado(ate);
        }

        BloqueadoAte = null;

        if (Senha.Confere(senha))
        {
            FalhasSeguidas = 0;
            UltimaEntradaEm = em;

            return ResultadoDaEntrada.Certa;
        }

        FalhasSeguidas++;

        if (FalhasSeguidas < TentativasAntesDoBloqueio)
        {
            return ResultadoDaEntrada.Errada(TentativasAntesDoBloqueio - FalhasSeguidas);
        }

        FalhasSeguidas = 0;
        BloqueadoAte = em + TempoDoBloqueio;

        return ResultadoDaEntrada.Bloqueado(BloqueadoAte.Value);
    }

    /// <summary>Troca a senha. Quem chama já conferiu a de agora, por <see cref="Entrar"/>.</summary>
    public void TrocarSenha(string nova, DateTimeOffset em)
    {
        RegraDaSenha.Exigir(nova, Faceis(Login, cnpj: Cnpj));

        if (Senha.Confere(nova))
        {
            throw new ExcecaoDeDominio("A senha nova é igual à de agora. Escolha outra.");
        }

        Senha = SenhaGuardada.De(nova);
        SenhaTrocadaEm = em;
    }

    public override string ToString() => Papel switch
    {
        PapelDoAcesso.Trabalhador => $"o acesso da matrícula {Login}",
        _ => $"o acesso {Login}",
    };

    /// <summary>
    /// Refaz o acesso gravado (ADR-0011): as regras de quem ele é valem na
    /// leitura — o trabalhador com a matrícula no login, o operador com o
    /// CNPJ, o login no formato.
    /// </summary>
    internal static Acesso Remontar(
        AcessoId id,
        string login,
        PapelDoAcesso papel,
        string nome,
        Matricula? matricula,
        Cnpj? cnpj,
        SenhaGuardada senha,
        int falhasSeguidas,
        DateTimeOffset? bloqueadoAte,
        DateTimeOffset criadoEm,
        DateTimeOffset senhaTrocadaEm,
        DateTimeOffset? ultimaEntradaEm)
    {
        ArgumentNullException.ThrowIfNull(id);
        ArgumentNullException.ThrowIfNull(senha);

        var certo = papel switch
        {
            PapelDoAcesso.Trabalhador => matricula is not null && cnpj is null && login == matricula.ToString(),
            PapelDoAcesso.Escalador => matricula is null && cnpj is null && LoginValido().IsMatch(login),
            PapelDoAcesso.Operador => matricula is null && cnpj is not null && LoginValido().IsMatch(login),
            _ => false,
        };

        if (!certo || falhasSeguidas is < 0 or >= TentativasAntesDoBloqueio)
        {
            throw new ExcecaoDeDominio($"O acesso {login} gravado não confere com o papel {papel}.");
        }

        return new Acesso(id, login, papel, NomeExigido(nome), matricula, cnpj, senha, criadoEm)
        {
            FalhasSeguidas = falhasSeguidas,
            BloqueadoAte = bloqueadoAte,
            SenhaTrocadaEm = senhaTrocadaEm,
            UltimaEntradaEm = ultimaEntradaEm,
        };
    }

    /// <summary>
    /// O login de quem não é trabalhador: começa por letra — nunca se
    /// confunde com uma matrícula — e tem de 3 a 40 letras, números, ponto,
    /// hífen ou sublinhado.
    /// </summary>
    private static string LoginDoOrgaoOuDoOperador(string login)
    {
        var normal = Normalizar(login);

        return LoginValido().IsMatch(normal)
            ? normal
            : throw new ExcecaoDeDominio(
                $"\"{login.Trim()}\" não serve de login: começa por letra e tem de 3 a 40 letras sem acento, números, ponto, hífen ou sublinhado.");
    }

    private static string NomeExigido(string nome) =>
        Textos.Problema(nome, "o nome de quem entra", TamanhoMaximoDoNome) is { } problema ? throw new ExcecaoDeDominio(problema) : nome.Trim();

    private static string[] Faceis(string login, Cpf? cpf = null, Cnpj? cnpj = null) =>
        [login, .. cpf is null ? [] : new[] { cpf.Numero, cpf.Formatado }, .. cnpj is null ? [] : new[] { cnpj.Numero, cnpj.Formatado }];

    [GeneratedRegex("^[a-z][a-z0-9._-]{2,39}$", RegexOptions.CultureInvariant)]
    private static partial Regex LoginValido();
}
