using EscalaAvulsos.Dominio.Escalacoes;
using EscalaAvulsos.Dominio.Identificacao;
using static EscalaAvulsos.Dominio.Testes.Escalacoes.EscalacoesDeTeste;

namespace EscalaAvulsos.Dominio.Testes.Escalacoes;

/*
 * A prévia é a escala feita com o que se sabe agora, antes de a habilitação
 * fechar: a mesma conta, sem gravar nada (ADR-0026).
 */
public sealed class PreviaDaEscalaTests
{
    [Fact]
    public void Com_a_janela_aberta_a_previa_diz_o_mesmo_que_a_escala_diria()
    {
        var tarde = new TardeDeQuinta();

        var previa = Escalador.Previa(tarde.Escalacao, [tarde.Requisicao], tarde.Trabalhadores, tarde.Jornadas, tarde.Rodizio, Descanso.DaLei, Em(5, 8));
        var escala = tarde.Escalar();

        Assert.Equal(escala.Situacoes.Select(situacao => situacao.ToString()), previa.Situacoes.Select(situacao => situacao.ToString()));
        Assert.Equal((3, Em(5, 8)), (previa.VagasPedidas, previa.Em));
        Assert.Empty(previa.VagasNaoPreenchidas);
        Assert.Equal(tarde.Escalacao.Periodo, previa.Periodo);
    }

    [Fact]
    public void Diz_a_cada_habilitado_se_a_vez_chegaria_e_quem_nao_se_habilitou_nao_aparece()
    {
        var tarde = new TardeDeQuinta();

        var previa = Escalador.Previa(tarde.Escalacao, [tarde.Requisicao], tarde.Trabalhadores, tarde.Jornadas, tarde.Rodizio, Descanso.DaLei, Em(5, 2));

        Assert.True(previa.SituacaoDe(Matricula.De(4127))!.Escalado);
        Assert.Equal(
            "Benedito Lima (matrícula 4130) ficou fora da escala: como estivador, o rodízio parou 2 posições antes da sua vez.",
            previa.SituacaoDe(Matricula.De(4130))!.ToString());
        Assert.Null(previa.SituacaoDe(Matricula.De(9999)));
    }

    [Fact]
    public void Sem_requisicao_ainda_ninguem_entraria()
    {
        var tarde = new TardeDeQuinta();

        var previa = Escalador.Previa(tarde.Escalacao, [], tarde.Trabalhadores, tarde.Jornadas, tarde.Rodizio, Descanso.DaLei, Em(5, 2));

        Assert.Equal(0, previa.VagasPedidas);
        Assert.All(previa.Situacoes, situacao => Assert.False(situacao.Escalado));
    }
}
