using System.Security.Claims;
using EscalaAvulsos.Api.Http;
using EscalaAvulsos.Api.Seguranca;
using EscalaAvulsos.Dominio.Acessos;
using EscalaAvulsos.Dominio.Comum;
using EscalaAvulsos.Dominio.Identificacao;
using EscalaAvulsos.Infraestrutura.Persistencia;
using EscalaAvulsos.Infraestrutura.Persistencia.Repositorios;
using Microsoft.AspNetCore.Http.HttpResults;

namespace EscalaAvulsos.Api.Recursos.Acesso;

/// <summary>A matrícula, ou o login, e a senha.</summary>
public sealed record PedidoDeEntrada(string Login, string Senha);

/// <summary>O primeiro acesso do trabalhador: a matrícula, o CPF do cadastro e a senha que ele escolheu.</summary>
public sealed record PedidoDePrimeiroAcesso(string Matricula, string Cpf, string Senha);

/// <summary>A senha de agora, conferida antes da troca, e a nova.</summary>
public sealed record PedidoDeTrocaDeSenha(string Atual, string Nova);

/// <summary>O acesso emitido: o token para o cabeçalho Authorization, até quando vale, o papel e o nome de quem entrou.</summary>
public sealed record AcessoResposta(string Token, DateTimeOffset VenceEm, string Papel, string Nome)
{
    internal static AcessoResposta De(AcessoEmitido emitido, Dominio.Acessos.Acesso acesso) =>
        new(emitido.Token, emitido.VenceEm, acesso.Papel switch
        {
            PapelDoAcesso.Trabalhador => Papeis.Trabalhador,
            PapelDoAcesso.Escalador => Papeis.Escalador,
            _ => Papeis.Operador,
        }, acesso.Nome);
}

/// <summary>
/// A entrada pela matrícula e pela senha (ADR-0025): entrar, o primeiro
/// acesso do trabalhador, trocar a senha, e o escalador liberando um novo
/// primeiro acesso para quem esqueceu a senha.
/// </summary>
/// <remarks>
/// <para>
/// A entrada e o primeiro acesso são os únicos endpoints sem token, e cada
/// endereço faz um número limitado de tentativas por minuto. A senha errada
/// não diz se o erro foi da matrícula ou da senha — mas diz quantas
/// tentativas restam, para quem tem a vista cansada não se bloquear sem
/// saber.
/// </para>
/// <para>
/// O login que não existe gasta o mesmo tempo da senha conferida: pela
/// demora, quem tenta não descobre que errou o login.
/// </para>
/// </remarks>
public sealed class RecursoDoAcesso : IRecursoDaApi
{
    private const string SoDeQuemPede =
        "A conta das senhas erradas é só deste acesso: se outra tentativa gravou no meio, o servidor lê de novo e confere outra vez.";

    public void Mapear(IEndpointRouteBuilder api)
    {
        var acesso = api.MapGroup("/acesso").WithTags("Acesso");

        acesso.MapPost("/entrada", Entrar)
            .AbertoParaQuemNaoEntrou("Sem token: é aqui que ele se consegue.")
            .DispensandoAVersaoLida(SoDeQuemPede);
        acesso.MapPost("/primeiro", PrimeiroAcesso)
            .AbertoParaQuemNaoEntrou("Sem token: o trabalhador ainda não tem senha.")
            .DispensandoAVersaoLida("A matrícula identifica o acesso: o segundo primeiro acesso é recusado com 409.");
        acesso.MapPut("/senha", TrocarSenha)
            .RequireAuthorization(Politicas.Entrou)
            .DispensandoAVersaoLida(SoDeQuemPede);

        api.MapDelete("/trabalhadores/{matricula:int}/acesso", Liberar)
            .WithTags("Acesso")
            .RequireAuthorization(Politicas.Escalar)
            .DispensandoAVersaoLida("Apagar o acesso não depende do que mais mudou nele: sem acesso, o trabalhador faz o primeiro de novo.");
    }

    private static Task<Ok<AcessoResposta>> Entrar(
        PedidoDeEntrada pedido,
        RepositorioDeAcessos acessos,
        EmissorDeAcessos emissor,
        TimeProvider relogio,
        CancellationToken cancelamento) =>
        Repeticao.AteGravar(async () =>
        {
            var lido = await acessos.DoLogin(pedido.Login, cancelamento);

            if (lido is null)
            {
                SenhaGuardada.GastarOTempoDeUmaConferencia(pedido.Senha);

                throw new SenhaNaoConfere("A matrícula ou a senha não conferem. Confira os dois e tente de novo.");
            }

            var conferido = await Conferir(acessos, lido, pedido.Senha, relogio, "A matrícula ou a senha não conferem", cancelamento);

            return TypedResults.Ok(AcessoResposta.De(emissor.Emitir(conferido), conferido));
        });

    private static async Task<Ok<AcessoResposta>> PrimeiroAcesso(
        PedidoDePrimeiroAcesso pedido,
        RepositorioDeTrabalhadores trabalhadores,
        RepositorioDeAcessos acessos,
        EmissorDeAcessos emissor,
        TimeProvider relogio,
        CancellationToken cancelamento)
    {
        var matricula = Matricula.De(pedido.Matricula);
        var cpf = Cpf.De(pedido.Cpf);

        // A matrícula que não existe e o CPF de outra pessoa dão a mesma resposta: o primeiro acesso não diz quem está no cadastro.
        var trabalhador = (await trabalhadores.ObterPelaMatricula(matricula, cancelamento))?.Agregado
            ?? throw new ExcecaoDeDominio("A matrícula e o CPF não conferem com o cadastro. Confira os dois números.");

        if (await acessos.DaMatricula(matricula, cancelamento) is not null)
        {
            throw new AgregadoJaExiste(
                $"A matrícula {matricula} já fez o primeiro acesso e tem senha. Se esqueceu a senha, peça ao escalador para liberar um novo primeiro acesso.");
        }

        var acesso = Dominio.Acessos.Acesso.DoTrabalhador(trabalhador, cpf, pedido.Senha, relogio.GetUtcNow());
        await acessos.Adicionar(acesso, cancelamento);

        return TypedResults.Ok(AcessoResposta.De(emissor.Emitir(acesso), acesso));
    }

    private static Task<NoContent> TrocarSenha(
        PedidoDeTrocaDeSenha pedido,
        RepositorioDeAcessos acessos,
        TimeProvider relogio,
        HttpContext http,
        CancellationToken cancelamento) =>
        Repeticao.AteGravar(async () =>
        {
            var login = http.User.FindFirstValue("sub") ?? string.Empty;
            var lido = await acessos.DoLogin(login, cancelamento)
                ?? throw new AgregadoNaoEncontrado("Este acesso não entra pela senha: não há senha para trocar.");

            var conferido = await Conferir(acessos, lido, pedido.Atual, relogio, "A senha de agora não confere", cancelamento, gravarSeCerta: false);
            conferido.TrocarSenha(pedido.Nova, relogio.GetUtcNow());
            await acessos.Atualizar(conferido, lido.Versao, cancelamento);

            return TypedResults.NoContent();
        });

    private static async Task<NoContent> Liberar(int matricula, RepositorioDeAcessos acessos, CancellationToken cancelamento) =>
        await acessos.RemoverDaMatricula(Matricula.De(matricula), cancelamento)
            ? TypedResults.NoContent()
            : throw new AgregadoNaoEncontrado($"A matrícula {matricula} não tem acesso: ela já pode fazer o primeiro acesso.");

    /// <summary>
    /// Confere a senha e grava como foi — a senha errada conta, o bloqueio
    /// fica. Lança se não entrou; devolve o acesso, se entrou.
    /// </summary>
    private static async Task<Dominio.Acessos.Acesso> Conferir(
        RepositorioDeAcessos acessos,
        Versionado<Dominio.Acessos.Acesso> lido,
        string senha,
        TimeProvider relogio,
        string erro,
        CancellationToken cancelamento,
        bool gravarSeCerta = true)
    {
        var acesso = lido.Agregado;
        var resultado = acesso.Entrar(senha, relogio.GetUtcNow());

        if (!resultado.Entrou || gravarSeCerta)
        {
            await acessos.Atualizar(acesso, lido.Versao, cancelamento);
        }

        if (resultado.BloqueadoAte is { } ate)
        {
            throw new AcessoBloqueado(resultado.Aviso, ate);
        }

        if (!resultado.Entrou)
        {
            throw new SenhaNaoConfere($"{erro}. {resultado.Aviso}");
        }

        return acesso;
    }
}
