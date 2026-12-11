using System.Net;
using System.Text.Json;
using EscalaAvulsos.Api.Recursos.Acesso;
using EscalaAvulsos.Api.Recursos.Trabalhadores;
using EscalaAvulsos.Dominio.Acessos;
using EscalaAvulsos.Dominio.Testes.Trabalhadores;
using EscalaAvulsos.Infraestrutura.Persistencia.Repositorios;
using EscalaAvulsos.Infraestrutura.Testes.Persistencia;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using static EscalaAvulsos.Api.Testes.Novembro;

namespace EscalaAvulsos.Api.Testes;

/*
 * A entrada pela matrícula e pela senha (ADR-0025): o primeiro acesso com o
 * CPF do cadastro, a entrada, as senhas erradas contadas até o bloqueio, a
 * troca, e o escalador liberando um novo primeiro acesso a quem esqueceu.
 */
public sealed class AcessoPelaSenhaTests(BancoDeTestes bancos) : TestesDaApi(bancos)
{
    private const string Senha = "280419";

    private static readonly string CpfDoAntonio = TrabalhadoresDeTeste.CpfDaMatricula(4127).Formatado;

    [Fact]
    public async Task O_trabalhador_faz_o_primeiro_acesso_com_o_cpf_e_depois_entra_com_a_matricula_e_a_senha()
    {
        await Escalador().CadastrarEstivador(4127, "Antônio Ferreira");
        Relogio.Acertar(Em(4, 8));

        var primeiro = await Anonimo().Enviar(HttpMethod.Post, "/api/acesso/primeiro", new PedidoDePrimeiroAcesso("4127", CpfDoAntonio, Senha)).LerComSucesso<AcessoResposta>();
        var entrada = await Anonimo().Enviar(HttpMethod.Post, "/api/acesso/entrada", new PedidoDeEntrada(" 4127 ", Senha)).LerComSucesso<AcessoResposta>();

        Assert.Equal(("trabalhador", "Antônio Ferreira"), (primeiro.Papel, primeiro.Nome));
        Assert.Equal(("trabalhador", "Antônio Ferreira"), (entrada.Papel, entrada.Nome));
        Assert.InRange(entrada.VenceEm - DateTimeOffset.UtcNow, TimeSpan.FromDays(29.9), TimeSpan.FromDays(30));

        // O token emitido é o de sempre: com ele, o trabalhador vê o cadastro dele.
        var eu = await ComToken(entrada.Token).Ler("/api/eu").LerComSucesso<TrabalhadorResposta>();
        Assert.Equal(4127, eu.Matricula);
    }

    [Theory]
    [InlineData("4127", "111.444.777-35")]
    [InlineData("9999", "111.444.777-35")]
    public async Task A_matricula_que_nao_existe_e_o_cpf_de_outro_dao_a_mesma_resposta(string matricula, string cpf)
    {
        await Escalador().CadastrarEstivador(4127, "Antônio Ferreira");

        var resposta = await Anonimo().Enviar(HttpMethod.Post, "/api/acesso/primeiro", new PedidoDePrimeiroAcesso(matricula, cpf, Senha));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, resposta.StatusCode);
        Assert.Equal("A matrícula e o CPF não conferem com o cadastro. Confira os dois números.", (await resposta.Problema()).Detail);
    }

    [Fact]
    public async Task O_segundo_primeiro_acesso_e_409_e_a_senha_facil_e_recusada_dizendo_por_que()
    {
        await Escalador().CadastrarEstivador(4127, "Antônio Ferreira");

        var facil = await Anonimo().Enviar(HttpMethod.Post, "/api/acesso/primeiro", new PedidoDePrimeiroAcesso("4127", CpfDoAntonio, "123456"));
        await Anonimo().Enviar(HttpMethod.Post, "/api/acesso/primeiro", new PedidoDePrimeiroAcesso("4127", CpfDoAntonio, Senha)).ComSucesso();
        var segundo = await Anonimo().Enviar(HttpMethod.Post, "/api/acesso/primeiro", new PedidoDePrimeiroAcesso("4127", CpfDoAntonio, "outra-senha"));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, facil.StatusCode);
        Assert.Equal("A senha não pode ser uma sequência, como 123456 ou 654321: é a primeira que alguém tentaria.", (await facil.Problema()).Detail);
        Assert.Equal(HttpStatusCode.Conflict, segundo.StatusCode);
        Assert.StartsWith("A matrícula 4127 já fez o primeiro acesso e tem senha.", (await segundo.Problema()).Detail, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_senha_errada_diz_quantas_tentativas_restam_e_a_quinta_bloqueia_por_quinze_minutos()
    {
        await PrimeiroAcesso();
        Relogio.Acertar(Em(4, 8));

        var respostas = new List<HttpResponseMessage>();

        for (var tentativa = 0; tentativa < 5; tentativa++)
        {
            respostas.Add(await Entrar("4127", "errada-" + tentativa));
        }

        var comACertaBloqueado = await Entrar("4127", Senha);
        Relogio.Acertar(Em(4, 8, 15));
        var depois = await Entrar("4127", Senha);

        Assert.All(respostas[..4], resposta => Assert.Equal(HttpStatusCode.UnprocessableEntity, resposta.StatusCode));
        Assert.Equal(
            "A matrícula ou a senha não conferem. Restam 4 tentativas antes de o acesso ficar bloqueado por 15 minutos.",
            (await respostas[0].Problema()).Detail);
        Assert.Equal(
            "A matrícula ou a senha não conferem. Atenção: mais uma senha errada e o acesso fica bloqueado por 15 minutos.",
            (await respostas[3].Problema()).Detail);

        var bloqueio = await respostas[4].Problema();
        Assert.Equal(HttpStatusCode.Locked, respostas[4].StatusCode);
        Assert.StartsWith("Foram 5 senhas erradas seguidas: o acesso fica bloqueado por 15 minutos. Tente de novo às 8h15, com calma.", bloqueio.Detail, StringComparison.Ordinal);
        Assert.Equal(Em(4, 8, 15), ((JsonElement)bloqueio.Extensions["bloqueadoAte"]!).GetDateTimeOffset());
        Assert.Equal("900", respostas[4].Headers.RetryAfter?.ToString());

        Assert.Equal(HttpStatusCode.Locked, comACertaBloqueado.StatusCode);
        Assert.Equal(HttpStatusCode.OK, depois.StatusCode);
    }

    [Fact]
    public async Task O_login_que_nao_existe_e_a_senha_errada_dao_a_mesma_resposta()
    {
        await PrimeiroAcesso();

        var semLogin = await Entrar("9999", Senha);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, semLogin.StatusCode);
        Assert.Equal("A matrícula ou a senha não conferem. Confira os dois e tente de novo.", (await semLogin.Problema()).Detail);
    }

    [Fact]
    public async Task Quem_entrou_troca_a_senha_conferindo_a_de_agora()
    {
        var token = (await PrimeiroAcesso()).Token;

        var errada = await ComToken(token).Enviar(HttpMethod.Put, "/api/acesso/senha", new PedidoDeTrocaDeSenha("nao-e-essa", "maré-alta-77"));
        await ComToken(token).Enviar(HttpMethod.Put, "/api/acesso/senha", new PedidoDeTrocaDeSenha(Senha, "maré-alta-77")).ComSucesso();

        Assert.Equal(HttpStatusCode.UnprocessableEntity, errada.StatusCode);
        Assert.StartsWith("A senha de agora não confere.", (await errada.Problema()).Detail, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Entrar("4127", Senha)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Entrar("4127", "maré-alta-77")).StatusCode);
    }

    [Fact]
    public async Task O_escalador_libera_um_novo_primeiro_acesso_para_quem_esqueceu_a_senha_e_o_trabalhador_nao_pode()
    {
        await PrimeiroAcesso();

        var peloTrabalhador = await Trabalhador(4127).Enviar(HttpMethod.Delete, "/api/trabalhadores/4127/acesso");
        await Escalador().Enviar(HttpMethod.Delete, "/api/trabalhadores/4127/acesso").ComSucesso();
        var deNovo = await Escalador().Enviar(HttpMethod.Delete, "/api/trabalhadores/4127/acesso");
        var novoPrimeiro = await Anonimo().Enviar(HttpMethod.Post, "/api/acesso/primeiro", new PedidoDePrimeiroAcesso("4127", CpfDoAntonio, "nova-senha-9"));

        Assert.Equal(HttpStatusCode.Forbidden, peloTrabalhador.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, deNovo.StatusCode);
        Assert.Equal(HttpStatusCode.OK, novoPrimeiro.StatusCode);
    }

    [Fact]
    public async Task O_escalador_e_o_operador_entram_com_o_login_e_saem_com_o_papel_deles()
    {
        await using (var escopo = Servicos.CreateAsyncScope())
        {
            var acessos = escopo.ServiceProvider.GetRequiredService<RepositorioDeAcessos>();
            await acessos.Adicionar(Acesso.DoEscalador("Helena.Martins", "Helena Martins", "cais-do-porto", DateTimeOffset.UtcNow), Cancelamento);
            await acessos.Adicionar(
                Acesso.DoOperador("cais-forte", new Dominio.Requisicoes.OperadorPortuario("Cais Forte Operações Portuárias", Dominio.Identificacao.Cnpj.De("11.222.333/0001-81")), "navio-no-berco", DateTimeOffset.UtcNow),
                Cancelamento);
        }

        var escalador = await Anonimo().Enviar(HttpMethod.Post, "/api/acesso/entrada", new PedidoDeEntrada("helena.martins", "cais-do-porto")).LerComSucesso<AcessoResposta>();
        var operador = await Anonimo().Enviar(HttpMethod.Post, "/api/acesso/entrada", new PedidoDeEntrada("CAIS-FORTE", "navio-no-berco")).LerComSucesso<AcessoResposta>();

        Assert.Equal(("escalador", "Helena Martins"), (escalador.Papel, escalador.Nome));
        Assert.Equal(("operador", "Cais Forte Operações Portuárias"), (operador.Papel, operador.Nome));
        Assert.InRange(escalador.VenceEm - DateTimeOffset.UtcNow, TimeSpan.FromHours(11.9), TimeSpan.FromHours(12));
        await ComToken(escalador.Token).CadastrarEstivador(4127, "Antônio Ferreira");

        // O operador passa pela autorização: a requisição que não existe é 404, e não 403.
        Assert.Equal(HttpStatusCode.NotFound, (await ComToken(operador.Token).Ler($"/api/requisicoes/{Guid.NewGuid()}")).StatusCode);
    }

    [Fact]
    public async Task O_token_de_quem_nao_entra_pela_senha_nao_troca_senha()
    {
        var resposta = await Trabalhador(4127).Enviar(HttpMethod.Put, "/api/acesso/senha", new PedidoDeTrocaDeSenha(Senha, "maré-alta-77"));

        Assert.Equal(HttpStatusCode.NotFound, resposta.StatusCode);
    }

    private async Task<AcessoResposta> PrimeiroAcesso()
    {
        await Escalador().CadastrarEstivador(4127, "Antônio Ferreira");

        return await Anonimo().Enviar(HttpMethod.Post, "/api/acesso/primeiro", new PedidoDePrimeiroAcesso("4127", CpfDoAntonio, Senha)).LerComSucesso<AcessoResposta>();
    }

    private Task<HttpResponseMessage> Entrar(string login, string senha) =>
        Anonimo().Enviar(HttpMethod.Post, "/api/acesso/entrada", new PedidoDeEntrada(login, senha));
}

/// <summary>O limite de tentativas por endereço: três por minuto, para o teste não precisar de vinte.</summary>
public sealed class LimiteDasTentativasTests(BancoDeTestes bancos) : TestesDaApi(bancos)
{
    protected override void Configurar(IWebHostBuilder api) => api.UseSetting("Acesso:TentativasPorMinuto", "3");

    [Fact]
    public async Task Passou_do_limite_e_429_antes_de_conferir_a_senha()
    {
        var respostas = new List<HttpResponseMessage>();

        for (var tentativa = 0; tentativa < 4; tentativa++)
        {
            respostas.Add(await Anonimo().Enviar(HttpMethod.Post, "/api/acesso/entrada", new PedidoDeEntrada("4127", "qualquer-uma")));
        }

        Assert.All(respostas[..3], resposta => Assert.Equal(HttpStatusCode.UnprocessableEntity, resposta.StatusCode));
        Assert.Equal(HttpStatusCode.TooManyRequests, respostas[3].StatusCode);
        Assert.EndsWith("problemas.md#muitas-tentativas", (await respostas[3].Problema()).Type, StringComparison.Ordinal);
    }
}
