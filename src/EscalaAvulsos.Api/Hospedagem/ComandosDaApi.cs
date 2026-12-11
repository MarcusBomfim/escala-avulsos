using EscalaAvulsos.Dominio.Acessos;
using EscalaAvulsos.Dominio.Comum;
using EscalaAvulsos.Dominio.Identificacao;
using EscalaAvulsos.Dominio.Requisicoes;
using EscalaAvulsos.Infraestrutura.Persistencia;
using EscalaAvulsos.Infraestrutura.Persistencia.Repositorios;

namespace EscalaAvulsos.Api.Hospedagem;

/// <summary>
/// Os comandos da API, para quem cuida do servidor (ADR-0025, ADR-0027):
/// <list type="bullet">
/// <item><c>demonstracao</c> — monta o porto de demonstração no banco;</item>
/// <item><c>criar-acesso escalador LOGIN "NOME"</c> — o acesso de alguém do órgão gestor;</item>
/// <item><c>criar-acesso operador LOGIN "NOME" CNPJ</c> — o de um operador portuário.</item>
/// </list>
/// A senha do acesso vem da variável ESCALA_SENHA, ou é pedida no terminal:
/// nunca na linha de comando, onde fica no histórico. O resto dos argumentos,
/// a partir do primeiro que começa por <c>--</c>, é configuração, como na API.
/// </summary>
internal static class ComandosDaApi
{
    /// <summary>O comando e os argumentos dele; e o que é configuração.</summary>
    public static (string[] Comando, string[] Configuracao) Separar(string[] args)
    {
        ArgumentNullException.ThrowIfNull(args);

        if (args is not ["demonstracao" or "criar-acesso", ..])
        {
            return ([], args);
        }

        var fim = Array.FindIndex(args, argumento => argumento.StartsWith("--", StringComparison.Ordinal));

        return fim < 0 ? (args, []) : (args[..fim], args[fim..]);
    }

    /// <returns>O código de saída: 0 deu certo, 1 o pedido não serve, 2 o uso está errado.</returns>
    public static async Task<int> Rodar(WebApplication app, string[] comando)
    {
        ArgumentNullException.ThrowIfNull(app);

        try
        {
            switch (comando)
            {
                case ["demonstracao"]:
                    Mostrar(await PortoDeDemonstracao.Montar(app.Services));
                    return 0;
                case ["criar-acesso", "escalador", var login, var nome]:
                    return await CriarAcesso(app, agora => Acesso.DoEscalador(login, nome, Senha(), agora));
                case ["criar-acesso", "operador", var login, var nome, var cnpj]:
                    return await CriarAcesso(app, agora => Acesso.DoOperador(login, new OperadorPortuario(nome, Cnpj.De(cnpj)), Senha(), agora));
                default:
                    await Console.Error.WriteLineAsync(
                        "Uso: demonstracao | criar-acesso escalador LOGIN \"NOME\" | criar-acesso operador LOGIN \"NOME\" CNPJ (a senha vem de ESCALA_SENHA, ou é pedida).");
                    return 2;
            }
        }
        catch (Exception erro) when (erro is ExcecaoDeDominio or AgregadoJaExiste)
        {
            await Console.Error.WriteLineAsync(erro.Message);

            return 1;
        }
    }

    private static async Task<int> CriarAcesso(WebApplication app, Func<DateTimeOffset, Acesso> novo)
    {
        await using var escopo = app.Services.CreateAsyncScope();
        var acesso = novo(app.Services.GetRequiredService<TimeProvider>().GetUtcNow());
        await escopo.ServiceProvider.GetRequiredService<RepositorioDeAcessos>().Adicionar(acesso);
        Console.WriteLine($"Pronto: {acesso} ({acesso.Nome}) entra com o login {acesso.Login} e a senha dada.");

        return 0;
    }

    private static string Senha()
    {
        if (Environment.GetEnvironmentVariable("ESCALA_SENHA") is { Length: > 0 } daVariavel)
        {
            return daVariavel;
        }

        Console.Write("Senha do acesso: ");

        return Console.ReadLine() ?? string.Empty;
    }

    private static void Mostrar(DemonstracaoMontada montada) => Console.Write(Descrever(montada));

    /// <summary>O que a demonstração montou, e os acessos para entrar nela — as senhas aparecem só aqui.</summary>
    public static string Descrever(DemonstracaoMontada montada)
    {
        ArgumentNullException.ThrowIfNull(montada);

        var texto = new System.Text.StringBuilder();
        texto.AppendLine(System.Globalization.CultureInfo.InvariantCulture,
            $"O porto de demonstração está no banco: {montada.Trabalhadores} estivadores, {montada.Escalacoes} escalações abertas agora, {montada.Requisicoes} requisições novas e {montada.Habilitacoes} habilitações.");
        texto.AppendLine();
        texto.AppendLine("Acessos (as senhas só aparecem agora):");

        foreach (var (login, senha, quem) in montada.Acessos)
        {
            texto.AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"  {login,-12} {senha,-12} {quem}");
        }

        texto.AppendLine();
        texto.AppendLine("Trabalhadores para o primeiro acesso, com a matrícula e o CPF (os dados são inventados):");

        foreach (var (matricula, nome, cpf, funcoes) in montada.ParaOPrimeiroAcesso)
        {
            texto.AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"  {matricula}  {cpf}  {nome}: {funcoes}");
        }

        return texto.ToString();
    }
}
