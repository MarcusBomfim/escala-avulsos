using EscalaAvulsos.Dominio.Acessos;
using EscalaAvulsos.Dominio.Identificacao;
using EscalaAvulsos.Dominio.Requisicoes;
using EscalaAvulsos.Dominio.Testes.Trabalhadores;
using EscalaAvulsos.Infraestrutura.Persistencia;
using Npgsql;

namespace EscalaAvulsos.Infraestrutura.Testes.Persistencia;

/*
 * O acesso gravado: o login único, a matrícula única, a senha só como
 * resumo, e a versão que conta as duas senhas erradas de duas tentativas
 * ao mesmo tempo (ADR-0025).
 */
public sealed class AcessosNoBancoTests(BancoDeTestes bancos) : TestesComBanco(bancos)
{
    private const string Senha = "280419";

    private static readonly DateTimeOffset As8h = new(2026, 12, 10, 8, 0, 0, TimeSpan.FromHours(-3));

    [Fact]
    public async Task O_acesso_gravado_volta_inteiro_e_e_achado_pelo_login_sem_diferenca_de_maiusculas()
    {
        var operador = new OperadorPortuario("Cais Forte Operações Portuárias", Cnpj.De("11.222.333/0001-81"));
        var caisForte = Acesso.DoOperador("cais-forte", operador, Senha, As8h);
        var antonio = DoAntonio();

        await using (var sessao = Banco.NovaSessao())
        {
            await sessao.Acessos.Adicionar(caisForte, Cancelamento);
            await sessao.Acessos.Adicionar(antonio, Cancelamento);
        }

        await using var outra = Banco.NovaSessao();
        var lido = (await outra.Acessos.DoLogin("  CAIS-Forte ", Cancelamento))!;
        var doAntonio = (await outra.Acessos.DaMatricula(Matricula.De(4127), Cancelamento))!;

        Assert.Equal(1, lido.Versao);
        Assert.Equal((caisForte.Id, PapelDoAcesso.Operador, operador, caisForte.Senha.Texto), (lido.Agregado.Id, lido.Agregado.Papel, lido.Agregado.Operador, lido.Agregado.Senha.Texto));
        Assert.True(lido.Agregado.Entrar(Senha, As8h).Entrou);
        Assert.Equal((Matricula.De(4127), "Antônio Ferreira"), (doAntonio.Agregado.Matricula, doAntonio.Agregado.Nome));
        Assert.Null(await outra.Acessos.DoLogin("4130", Cancelamento));
    }

    [Fact]
    public async Task O_trabalhador_faz_o_primeiro_acesso_uma_vez_so()
    {
        await using var sessao = Banco.NovaSessao();
        await sessao.Acessos.Adicionar(DoAntonio(), Cancelamento);

        var erro = await Assert.ThrowsAsync<AgregadoJaExiste>(() => sessao.Acessos.Adicionar(DoAntonio(), Cancelamento));

        Assert.Equal(
            "A matrícula 4127 já fez o primeiro acesso e tem senha. Se esqueceu a senha, peça ao escalador para liberar um novo primeiro acesso.",
            erro.Message);
    }

    [Fact]
    public async Task As_senhas_erradas_e_o_bloqueio_ficam_gravados_e_a_versao_lida_protege_a_conta()
    {
        await using (var sessao = Banco.NovaSessao())
        {
            await sessao.Acessos.Adicionar(DoAntonio(), Cancelamento);
        }

        await using var uma = Banco.NovaSessao();
        await using var outra = Banco.NovaSessao();
        var primeira = (await uma.Acessos.DoLogin("4127", Cancelamento))!;
        var segunda = (await outra.Acessos.DoLogin("4127", Cancelamento))!;

        primeira.Agregado.Entrar("errada1", As8h);
        Assert.Equal(2, await uma.Acessos.Atualizar(primeira.Agregado, primeira.Versao, Cancelamento));
        segunda.Agregado.Entrar("errada1", As8h);
        await Assert.ThrowsAsync<ConflitoDeConcorrencia>(() => outra.Acessos.Atualizar(segunda.Agregado, segunda.Versao, Cancelamento));

        var relido = (await outra.Acessos.DoLogin("4127", Cancelamento))!;
        Assert.Equal((2, 1), (relido.Versao, relido.Agregado.FalhasSeguidas));
    }

    [Fact]
    public async Task O_escalador_libera_um_novo_primeiro_acesso_apagando_o_de_agora()
    {
        await using var sessao = Banco.NovaSessao();
        await sessao.Acessos.Adicionar(DoAntonio(), Cancelamento);

        Assert.True(await sessao.Acessos.RemoverDaMatricula(Matricula.De(4127), Cancelamento));
        Assert.False(await sessao.Acessos.RemoverDaMatricula(Matricula.De(4127), Cancelamento));
        Assert.Null(await sessao.Acessos.DaMatricula(Matricula.De(4127), Cancelamento));
        await sessao.Acessos.Adicionar(DoAntonio(), Cancelamento);
    }

    [Theory]
    [InlineData("senha = '280419'", "ck_acessos_senha")]
    [InlineData("falhas_seguidas = 5", "ck_acessos_falhas_seguidas")]
    [InlineData("matricula = null", "ck_acessos_matricula")]
    [InlineData("cnpj = '11222333000181'", "ck_acessos_cnpj")]
    [InlineData("papel = 'Administrador', matricula = null", "ck_acessos_papel")]
    public async Task O_banco_recusa_o_acesso_que_nao_confere(string mudanca, string restricao)
    {
        await using (var sessao = Banco.NovaSessao())
        {
            await sessao.Acessos.Adicionar(DoAntonio(), Cancelamento);
        }

        var erro = await Assert.ThrowsAsync<PostgresException>(() => Banco.ExecutarComoDono($"update escala.acessos set {mudanca}"));

        Assert.Equal((PostgresErrorCodes.CheckViolation, restricao), (erro.SqlState, erro.ConstraintName));
    }

    private static Acesso DoAntonio() =>
        Acesso.DoTrabalhador(TrabalhadoresDeTeste.Estivador(4127, "Antônio Ferreira"), TrabalhadoresDeTeste.CpfDaMatricula(4127), Senha, As8h);
}
