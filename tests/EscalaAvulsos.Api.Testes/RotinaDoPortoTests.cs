using EscalaAvulsos.Api.Hospedagem;
using EscalaAvulsos.Api.Recursos.Acesso;
using EscalaAvulsos.Api.Recursos.Escalacoes;
using EscalaAvulsos.Api.Recursos.Escalas;
using EscalaAvulsos.Api.Rotina;
using EscalaAvulsos.Dominio.Testes.Trabalhadores;
using EscalaAvulsos.Infraestrutura.Testes.Persistencia;
using Microsoft.Extensions.DependencyInjection;
using static EscalaAvulsos.Api.Testes.Novembro;
using static EscalaAvulsos.Api.Testes.TardeDeQuintaPelaApi;

namespace EscalaAvulsos.Api.Testes;

/*
 * A rotina do porto (ADR-0027): abre as escalações dos próximos dias de cada
 * categoria que tem gente, e faz a escala quando a habilitação fecha — sem
 * repetir o que já fez. Aqui o teste a gira, com o relógio dele.
 */
public sealed class RotinaDoPortoTests(BancoDeTestes bancos) : TestesDaApi(bancos)
{
    private RotinaDoPorto Rotina => Servicos.GetRequiredService<RotinaDoPorto>();

    [Fact]
    public async Task Abre_os_periodos_que_ainda_nao_comecaram_de_hoje_ate_dois_dias_a_frente_uma_vez_so()
    {
        // Quarta, 04/11, às 20h: os quatro períodos de quinta e os quatro de sexta; os de quarta já começaram.
        await Escalador().CadastrarEstivador(4127, "Antônio Ferreira");
        Relogio.Acertar(Em(4, 20));

        var abertas = await Rotina.AbrirAsEscalacoes(Cancelamento);
        var deNovo = await Rotina.AbrirAsEscalacoes(Cancelamento);
        var lista = await Trabalhador(4127).Ler("/api/eu/habilitacoes").LerComSucesso<IReadOnlyList<MinhaHabilitacaoResposta>>();

        Assert.Equal((8, 0), (abertas, deNovo));
        Assert.Equal(
            ["05/11/2026, da 1h às 7h", "05/11/2026, das 7h às 13h", "05/11/2026, das 13h às 19h", "05/11/2026, das 19h à 1h",
             "06/11/2026, da 1h às 7h", "06/11/2026, das 7h às 13h", "06/11/2026, das 13h às 19h", "06/11/2026, das 19h à 1h"],
            lista.Select(escalacao => escalacao.Periodo.Descricao));
    }

    [Fact]
    public async Task Sem_trabalhador_numa_categoria_nao_abre_nada_para_ela()
    {
        Relogio.Acertar(Em(4, 20));

        Assert.Equal(0, await Rotina.AbrirAsEscalacoes(Cancelamento));
    }

    [Fact]
    public async Task Faz_a_escala_quando_a_habilitacao_fecha_e_nao_antes_nem_duas_vezes()
    {
        await new TardeDeQuintaPelaApi(Escalador, () => Operador(), Trabalhador, Relogio).Preparar();

        Relogio.Acertar(Em(5, 9, 59));
        var antes = await Rotina.EscalarAsQueFecharam(Cancelamento);
        Relogio.Acertar(Em(5, 10));
        var naHora = await Rotina.EscalarAsQueFecharam(Cancelamento);
        var deNovo = await Rotina.EscalarAsQueFecharam(Cancelamento);

        Assert.Equal((0, 1, 0), (antes, naHora, deNovo));
        var escala = await Escalador().Ler($"{DaTarde}/escala").LerComSucesso<EscalaResposta>();
        var doAntonio = Assert.Single(escala.Situacoes, situacao => situacao.Matricula == Antonio);
        Assert.Equal("Sinaleiro", doAntonio.Vaga!.Funcao);
    }

    [Fact]
    public async Task A_demonstracao_monta_um_porto_com_fila_e_os_acessos_para_entrar_nele_e_rodar_de_novo_nao_duplica()
    {
        Relogio.Acertar(Em(4, 20));

        var montada = await PortoDeDemonstracao.Montar(Servicos, Cancelamento);
        var outraVez = await PortoDeDemonstracao.Montar(Servicos, Cancelamento);

        Assert.Equal((72, 8), (montada.Trabalhadores, montada.Escalacoes));
        Assert.InRange(montada.Requisicoes, 8, 24);
        Assert.True(montada.Habilitacoes > 40, $"Só {montada.Habilitacoes} habilitações: a demonstração precisa de fila.");
        Assert.Equal(["escalador", "cais-forte", "mare-alta", "ponte-sul"], montada.Acessos.Select(acesso => acesso.Login));
        Assert.Equal((72, 0, 0, 0), (outraVez.Trabalhadores, outraVez.Escalacoes, outraVez.Requisicoes, outraVez.Habilitacoes));
        Assert.All(outraVez.Acessos, acesso => Assert.StartsWith("(já existia", acesso.Senha, StringComparison.Ordinal));

        // O escalador entra com a senha mostrada; o primeiro dos reservados faz o primeiro acesso e vê as escalas abertas, com navios e sem estar habilitado.
        var (login, senha, _) = montada.Acessos[0];
        await Anonimo().Enviar(HttpMethod.Post, "/api/acesso/entrada", new PedidoDeEntrada(login, senha)).ComSucesso();
        var reservado = montada.ParaOPrimeiroAcesso[0];
        Assert.Equal(TrabalhadoresDeTeste.CpfDaMatricula(reservado.Matricula).Formatado, reservado.Cpf);
        var token = (await Anonimo().Enviar(HttpMethod.Post, "/api/acesso/primeiro", new PedidoDePrimeiroAcesso(reservado.Matricula.ToString(System.Globalization.CultureInfo.InvariantCulture), reservado.Cpf, "maré-baixa-3")).LerComSucesso<AcessoResposta>()).Token;
        var abertas = await ComToken(token).Ler("/api/eu/habilitacoes").LerComSucesso<IReadOnlyList<MinhaHabilitacaoResposta>>();

        Assert.Equal(8, abertas.Count);
        Assert.All(abertas, aberta => Assert.NotEmpty(aberta.Navios));
        Assert.All(abertas, aberta => Assert.False(aberta.Habilitado));
        Assert.Contains(abertas, aberta => aberta.JanelaAberta && aberta.Habilitados > 20);
    }
}
