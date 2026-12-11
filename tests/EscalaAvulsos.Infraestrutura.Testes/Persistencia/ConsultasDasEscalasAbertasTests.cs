using EscalaAvulsos.Dominio.Escalacoes;
using EscalaAvulsos.Dominio.Identificacao;
using EscalaAvulsos.Dominio.Periodos;
using EscalaAvulsos.Dominio.Requisicoes;
using EscalaAvulsos.Dominio.Testes.Escalacoes;
using EscalaAvulsos.Dominio.Testes.Trabalhadores;
using EscalaAvulsos.Dominio.Trabalhadores;
using static EscalaAvulsos.Dominio.Testes.Escalacoes.EscalacoesDeTeste;
using static EscalaAvulsos.Dominio.Testes.Requisicoes.RequisicoesDeTeste;

namespace EscalaAvulsos.Infraestrutura.Testes.Persistencia;

/*
 * O que as escalas abertas (ADR-0026) e a rotina do porto (ADR-0027) leem:
 * as requisições dos próximos períodos de uma categoria, as escalações que
 * ainda esperam a escala, e as categorias que têm gente para escalar.
 */
public sealed class ConsultasDasEscalasAbertasTests(BancoDeTestes bancos) : TestesComBanco(bancos)
{
    [Fact]
    public async Task As_requisicoes_da_categoria_que_comecam_depois_vem_na_ordem_dos_periodos()
    {
        var deManha = new Requisicao(new DadosDaRequisicao(CaisForte, AtlanticoSul, CaisLeste, QuintaDeManha), [TernoDeConteiner()], QuartaAs10h);
        var aTarde = new Requisicao(TardeDeQuinta.DaTarde, [TernoDeConteiner()], QuartaAs10h);
        var daNoite = new Requisicao(new DadosDaRequisicao(CaisForte, AtlanticoSul, CaisLeste, QuintaATarde.Seguinte), [TernoDeConteiner()], QuartaAs10h);
        await Banco.Gravar([], [daNoite, aTarde, deManha]);

        await using var sessao = Banco.NovaSessao();
        var depoisDaManha = await sessao.Requisicoes.DaCategoriaQueComecamDepoisDe(Categoria.Estiva, QuintaDeManha.Inicio, Cancelamento);
        var daCapatazia = await sessao.Requisicoes.DaCategoriaQueComecamDepoisDe(Categoria.Capatazia, QuartaAs10h, Cancelamento);

        Assert.Equal([aTarde.Id, daNoite.Id], depoisDaManha.Select(requisicao => requisicao.Id));
        Assert.Empty(daCapatazia);
    }

    [Fact]
    public async Task As_escalacoes_sem_escala_sao_as_que_a_rotina_ainda_vai_escalar()
    {
        var tarde = new TardeDeQuinta();
        var daNoite = new Escalacao(Categoria.Estiva, QuintaATarde.Seguinte, CalendarioDaEscalacao.Padrao);
        var daCapatazia = new Escalacao(Categoria.Capatazia, QuintaATarde, CalendarioDaEscalacao.Padrao);
        await Banco.Gravar(tarde.Trabalhadores, [tarde.Requisicao], tarde.Escalacao, daNoite, daCapatazia);
        await Banco.FazerAEscala(tarde.Escalacao.Id, Em(5, 10));

        await using var sessao = Banco.NovaSessao();
        var semEscala = await sessao.Escalacoes.SemEscalaQueComecamEntre(Em(5, 0), Em(6, 0), Cancelamento);
        var soDaTarde = await sessao.Escalacoes.SemEscalaQueComecamEntre(Em(5, 0), Em(5, 19), Cancelamento);

        Assert.Equal([(Categoria.Capatazia, QuintaATarde), (Categoria.Estiva, daNoite.Periodo)], semEscala.Select(escalacao => (escalacao.Categoria, escalacao.Periodo)));
        Assert.Equal([daCapatazia.Id], soDaTarde.Select(escalacao => escalacao.Id));
    }

    [Fact]
    public async Task As_categorias_com_trabalhadores_vem_na_ordem_do_enum_uma_vez_cada()
    {
        var conferente = new Trabalhador(new DadosDoTrabalhador(
            Matricula.De(4142), "Ivo Nunes", TrabalhadoresDeTeste.CpfDaMatricula(4142), Categoria.ConferenciaDeCarga, Inscricao.Registrado));
        await Banco.Gravar([conferente, TrabalhadoresDeTeste.Estivador(4127), TrabalhadoresDeTeste.Estivador(4130, "Benedito Lima")], []);

        await using var sessao = Banco.NovaSessao();

        Assert.Equal([Categoria.Estiva, Categoria.ConferenciaDeCarga], await sessao.Trabalhadores.CategoriasComTrabalhadores(Cancelamento));
    }
}
