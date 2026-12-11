using System.Net;
using EscalaAvulsos.Api.Recursos.Escalacoes;
using EscalaAvulsos.Infraestrutura.Testes.Persistencia;
using static EscalaAvulsos.Api.Testes.Novembro;
using static EscalaAvulsos.Api.Testes.TardeDeQuintaPelaApi;

namespace EscalaAvulsos.Api.Testes;

/*
 * As escalas abertas pelo celular (ADR-0026): cada uma com os navios que
 * pedem gente, as vagas de cada função e quantos se habilitaram nelas — e,
 * para quem já se habilitou, a prévia: se a escala fosse feita agora, ele
 * entraria? A vez continua do rodízio; a prévia só a mostra antes.
 */
public sealed class EscalasAbertasTests(BancoDeTestes bancos) : TestesDaApi(bancos)
{
    private const string DaTardeDoTrabalhador = "/api/eu/habilitacoes/2026-11-05/Tarde";

    [Fact]
    public async Task A_escala_aberta_traz_os_navios_as_vagas_de_cada_funcao_e_quantos_se_habilitaram()
    {
        await TardeDeQuinta().Preparar();

        var tarde = Assert.Single(await Trabalhador(Antonio).Ler("/api/eu/habilitacoes").LerComSucesso<IReadOnlyList<MinhaHabilitacaoResposta>>());

        var navio = Assert.Single(tarde.Navios);
        Assert.Equal(
            ("Atlântico Sul", "IMO 9876543", "Terminal Cais Leste", "4", "Cais Forte Operações Portuárias", 3),
            (navio.Navio.Nome, navio.Navio.Imo, navio.Local.Terminal, navio.Local.Berco, navio.Operador.Nome, navio.TotalDeVagas));
        Assert.Equal([new VagasDaFuncaoResposta("Sinaleiro", 1, 2), new VagasDaFuncaoResposta("Estivador", 2, 6)], tarde.Vagas);
        Assert.Equal((6, false), (tarde.Habilitados, tarde.EscalaFeita));
    }

    [Fact]
    public async Task A_previa_diz_a_quem_se_habilitou_se_a_vez_dele_chegaria_com_a_vaga_ou_a_posicao_na_espera()
    {
        await TardeDeQuinta().Preparar();

        var doAntonio = await Trabalhador(Antonio).Ler(DaTardeDoTrabalhador).LerComSucesso<MinhaHabilitacaoResposta>();
        var doCarlos = await Trabalhador(Carlos).Ler(DaTardeDoTrabalhador).LerComSucesso<MinhaHabilitacaoResposta>();

        Assert.Equal((true, "Sinaleiro", 1), (doAntonio.Previa!.Entraria, doAntonio.Previa.Situacao.Vaga!.Funcao, doAntonio.Previa.Situacao.Vaga.Terno));
        Assert.Equal(Em(5, 6), doAntonio.Previa.Em);
        Assert.False(doCarlos.Previa!.Entraria);
        Assert.Null(doCarlos.Previa.Situacao.Vaga);
    }

    [Fact]
    public async Task Quem_desiste_fica_sem_previa_e_a_previa_dos_outros_anda()
    {
        await TardeDeQuinta().Preparar();

        var desistiu = await Trabalhador(Antonio).Enviar(HttpMethod.Delete, DaTardeDoTrabalhador).LerComSucesso<MinhaHabilitacaoResposta>();
        var doCarlos = await Trabalhador(Carlos).Ler(DaTardeDoTrabalhador).LerComSucesso<MinhaHabilitacaoResposta>();

        Assert.Equal((false, (PreviaResposta?)null, 5), (desistiu.Habilitado, desistiu.Previa, desistiu.Habilitados));
        Assert.Equal((true, "Sinaleiro"), (doCarlos.Previa!.Entraria, doCarlos.Previa.Situacao.Vaga!.Funcao));
    }

    [Fact]
    public async Task Feita_a_escala_a_previa_some_e_a_resposta_esta_em_minha_escala()
    {
        await TardeDeQuinta().Escalar();

        var tarde = await Trabalhador(Antonio).Ler(DaTardeDoTrabalhador).LerComSucesso<MinhaHabilitacaoResposta>();
        var lista = await Trabalhador(Antonio).Ler("/api/eu/habilitacoes").LerComSucesso<IReadOnlyList<MinhaHabilitacaoResposta>>();

        Assert.Equal((true, (PreviaResposta?)null), (tarde.EscalaFeita, tarde.Previa));
        Assert.True(Assert.Single(lista).EscalaFeita);
    }

    [Fact]
    public async Task Sem_requisicao_a_escala_aberta_vem_sem_navios_e_sem_vagas()
    {
        await Escalador().CadastrarEstivador(4127, "Antônio Ferreira");
        await Escalador().Enviar(HttpMethod.Put, "/api/escalacoes/Estiva/2026-11-05/Tarde").ComSucesso();
        Relogio.Acertar(Em(5, 6));

        var tarde = await Trabalhador(4127).Ler(DaTardeDoTrabalhador).LerComSucesso<MinhaHabilitacaoResposta>();

        Assert.Empty(tarde.Navios);
        Assert.Empty(tarde.Vagas);
        Assert.Equal(HttpStatusCode.OK, (await Trabalhador(4127).Ler("/api/eu/habilitacoes")).StatusCode);
    }

    private TardeDeQuintaPelaApi TardeDeQuinta() => new(Escalador, () => Operador(), Trabalhador, Relogio);
}
