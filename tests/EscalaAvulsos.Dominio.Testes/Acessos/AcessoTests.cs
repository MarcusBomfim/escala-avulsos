using EscalaAvulsos.Dominio.Acessos;
using EscalaAvulsos.Dominio.Comum;
using EscalaAvulsos.Dominio.Identificacao;
using EscalaAvulsos.Dominio.Requisicoes;
using EscalaAvulsos.Dominio.Testes.Trabalhadores;

namespace EscalaAvulsos.Dominio.Testes.Acessos;

public sealed class AcessoTests
{
    private const string Senha = "280419";

    private static readonly DateTimeOffset As8h = new(2026, 12, 10, 8, 0, 0, TimeSpan.FromHours(-3));

    [Fact]
    public void O_primeiro_acesso_do_trabalhador_confere_o_cpf_e_entra_pela_matricula()
    {
        var antonio = TrabalhadoresDeTeste.Estivador(4127, "Antônio Ferreira");

        var acesso = Acesso.DoTrabalhador(antonio, TrabalhadoresDeTeste.CpfDaMatricula(4127), Senha, As8h);

        Assert.Equal(("4127", PapelDoAcesso.Trabalhador, "Antônio Ferreira", Matricula.De(4127)), (acesso.Login, acesso.Papel, acesso.Nome, acesso.Matricula));
        Assert.Null(acesso.Cnpj);
        Assert.True(acesso.Entrar(Senha, As8h).Entrou);
        Assert.Equal("o acesso da matrícula 4127", acesso.ToString());
    }

    [Fact]
    public void Com_o_cpf_de_outro_o_primeiro_acesso_e_recusado()
    {
        var antonio = TrabalhadoresDeTeste.Estivador(4127, "Antônio Ferreira");

        var erro = Assert.Throws<ExcecaoDeDominio>(() => Acesso.DoTrabalhador(antonio, TrabalhadoresDeTeste.CpfDaMatricula(4130), Senha, As8h));

        Assert.Equal("A matrícula e o CPF não conferem com o cadastro. Confira os dois números.", erro.Message);
    }

    [Fact]
    public void Quem_teve_a_inscricao_cancelada_nao_cria_o_acesso()
    {
        var antonio = TrabalhadoresDeTeste.Estivador(4127, "Antônio Ferreira");
        antonio.CancelarInscricao(new DateOnly(2026, 12, 1), "aposentadoria");

        var erro = Assert.Throws<ExcecaoDeDominio>(() => Acesso.DoTrabalhador(antonio, TrabalhadoresDeTeste.CpfDaMatricula(4127), Senha, As8h));

        Assert.Equal("A inscrição da matrícula 4127 está cancelada desde 01/12/2026: o acesso não pode ser criado.", erro.Message);
    }

    [Fact]
    public void A_matricula_nao_serve_de_senha()
    {
        var antonio = TrabalhadoresDeTeste.Estivador(412789, "Antônio Ferreira");

        var erro = Assert.Throws<ExcecaoDeDominio>(() => Acesso.DoTrabalhador(antonio, TrabalhadoresDeTeste.CpfDaMatricula(412789), "412789", As8h));

        Assert.Equal("A senha não pode ser a sua matrícula nem o seu CPF: outras pessoas sabem esses números.", erro.Message);
    }

    [Fact]
    public void A_senha_nao_fica_guardada_ela_mesma_e_o_sal_muda_a_cada_vez()
    {
        var antonio = TrabalhadoresDeTeste.Estivador(4127, "Antônio Ferreira");

        var um = Acesso.DoTrabalhador(antonio, TrabalhadoresDeTeste.CpfDaMatricula(4127), Senha, As8h);
        var outro = Acesso.DoTrabalhador(antonio, TrabalhadoresDeTeste.CpfDaMatricula(4127), Senha, As8h);

        Assert.StartsWith("pbkdf2-sha512$210000$", um.Senha.Texto, StringComparison.Ordinal);
        Assert.DoesNotContain(Senha, um.Senha.Texto, StringComparison.Ordinal);
        Assert.NotEqual(um.Senha.Texto, outro.Senha.Texto);
        Assert.True(SenhaGuardada.Ler(um.Senha.Texto).Confere(Senha));
        Assert.Equal("(senha guardada)", um.Senha.ToString());
    }

    [Fact]
    public void Cinco_senhas_erradas_seguidas_bloqueiam_por_quinze_minutos_sem_nem_conferir_a_senha()
    {
        var acesso = DoAntonio();

        var erradas = Enumerable.Range(0, 4).Select(_ => acesso.Entrar("errada1", As8h)).ToList();
        var quinta = acesso.Entrar("errada1", As8h);
        var certaNoBloqueio = acesso.Entrar(Senha, As8h.AddMinutes(14));
        var depois = acesso.Entrar(Senha, As8h.AddMinutes(15));

        Assert.Equal([4, 3, 2, 1], erradas.Select(resultado => resultado.TentativasRestantes));
        Assert.All(erradas, resultado => Assert.False(resultado.Entrou));
        Assert.Equal((false, As8h.AddMinutes(15)), (quinta.Entrou, quinta.BloqueadoAte!.Value));
        Assert.Equal((false, As8h.AddMinutes(15)), (certaNoBloqueio.Entrou, certaNoBloqueio.BloqueadoAte!.Value));
        Assert.True(depois.Entrou);
        Assert.Equal((0, (DateTimeOffset?)null, As8h.AddMinutes(15)), (acesso.FalhasSeguidas, acesso.BloqueadoAte, acesso.UltimaEntradaEm!.Value));
    }

    [Fact]
    public void O_aviso_diz_quantas_tentativas_restam_e_a_hora_de_tentar_de_novo()
    {
        var acesso = DoAntonio();

        var avisos = Enumerable.Range(0, 5).Select(_ => acesso.Entrar("errada1", As8h).Aviso).ToList();

        Assert.Equal("Restam 4 tentativas antes de o acesso ficar bloqueado por 15 minutos.", avisos[0]);
        Assert.Equal("Atenção: mais uma senha errada e o acesso fica bloqueado por 15 minutos.", avisos[3]);
        Assert.Equal(
            "Foram 5 senhas erradas seguidas: o acesso fica bloqueado por 15 minutos. Tente de novo às 8h15, com calma. " +
            "Se esqueceu a senha, peça ao escalador para liberar um novo primeiro acesso.",
            avisos[4]);
        Assert.Empty(acesso.Entrar(Senha, As8h.AddMinutes(15)).Aviso);
    }

    [Fact]
    public void A_senha_certa_zera_as_erradas()
    {
        var acesso = DoAntonio();

        acesso.Entrar("errada1", As8h);
        acesso.Entrar("errada1", As8h);
        acesso.Entrar(Senha, As8h);
        var errada = acesso.Entrar("errada1", As8h);

        Assert.Equal(4, errada.TentativasRestantes);
    }

    [Fact]
    public void Troca_a_senha_por_outra_que_sirva()
    {
        var acesso = DoAntonio();

        var igual = Assert.Throws<ExcecaoDeDominio>(() => acesso.TrocarSenha(Senha, As8h));
        var fraca = Assert.Throws<ExcecaoDeDominio>(() => acesso.TrocarSenha("000000", As8h));
        acesso.TrocarSenha("maré cheia", As8h.AddDays(1));

        Assert.Equal("A senha nova é igual à de agora. Escolha outra.", igual.Message);
        Assert.StartsWith("A senha não pode ser o mesmo número", fraca.Message, StringComparison.Ordinal);
        Assert.Equal((false, true, As8h.AddDays(1)), (acesso.Entrar(Senha, As8h).Entrou, acesso.Entrar("maré cheia", As8h).Entrou, acesso.SenhaTrocadaEm));
    }

    [Fact]
    public void O_escalador_e_o_operador_entram_por_um_login_que_comeca_por_letra()
    {
        var operador = new OperadorPortuario("Cais Forte Operações Portuárias", Cnpj.De("11.222.333/0001-81"));

        var helena = Acesso.DoEscalador("  Helena.Martins ", "Helena Martins", Senha, As8h);
        var caisForte = Acesso.DoOperador("cais-forte", operador, Senha, As8h);
        var numero = Assert.Throws<ExcecaoDeDominio>(() => Acesso.DoEscalador("4127", "Helena Martins", Senha, As8h));

        Assert.Equal(("helena.martins", PapelDoAcesso.Escalador, "Helena Martins"), (helena.Login, helena.Papel, helena.Nome));
        Assert.Equal((PapelDoAcesso.Operador, operador), (caisForte.Papel, caisForte.Operador));
        Assert.Equal(
            "\"4127\" não serve de login: começa por letra e tem de 3 a 40 letras sem acento, números, ponto, hífen ou sublinhado.",
            numero.Message);
        Assert.Equal("o acesso helena.martins", helena.ToString());
    }

    [Fact]
    public void A_senha_guardada_fora_do_formato_e_recusada_na_leitura()
    {
        Assert.Throws<ExcecaoDeDominio>(() => SenhaGuardada.Ler("280419"));
        Assert.Throws<ExcecaoDeDominio>(() => SenhaGuardada.Ler("pbkdf2-sha512$0$AAAA$AAAA"));
        Assert.Throws<ExcecaoDeDominio>(() => SenhaGuardada.Ler("pbkdf2-sha512$210000$não é base64$AAAA"));
    }

    private static Acesso DoAntonio() =>
        Acesso.DoTrabalhador(TrabalhadoresDeTeste.Estivador(4127, "Antônio Ferreira"), TrabalhadoresDeTeste.CpfDaMatricula(4127), Senha, As8h);
}
