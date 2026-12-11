using EscalaAvulsos.Dominio.Acessos;

namespace EscalaAvulsos.Dominio.Testes.Acessos;

public sealed class RegraDaSenhaTests
{
    private static readonly string[] DoAntonio = ["4127", "52998412726", "529.984.127-26"];

    [Theory]
    [InlineData("280419")]
    [InlineData("maré cheia")]
    [InlineData("Estiva#2026")]
    public void Seis_numeros_ou_uma_frase_servem(string senha)
    {
        Assert.Null(RegraDaSenha.Problema(senha, DoAntonio));
    }

    [Theory]
    [InlineData("", "A senha precisa ter pelo menos 6 letras ou números.")]
    [InlineData("12345", "A senha precisa ter pelo menos 6 letras ou números.")]
    [InlineData("111111", "A senha não pode ser o mesmo número ou a mesma letra repetidos: é a primeira que alguém tentaria.")]
    [InlineData("123456", "A senha não pode ser uma sequência, como 123456 ou 654321: é a primeira que alguém tentaria.")]
    [InlineData("987654", "A senha não pode ser uma sequência, como 123456 ou 654321: é a primeira que alguém tentaria.")]
    [InlineData("ABCDEF", "A senha não pode ser uma sequência, como 123456 ou 654321: é a primeira que alguém tentaria.")]
    [InlineData("52998412726", "A senha não pode ser a sua matrícula nem o seu CPF: outras pessoas sabem esses números.")]
    [InlineData(" 280419", "A senha não pode começar nem terminar com espaço.")]
    public void O_que_se_adivinha_na_primeira_tentativa_e_recusado_com_o_motivo(string senha, string motivo)
    {
        Assert.Equal(motivo, RegraDaSenha.Problema(senha, DoAntonio));
    }

    [Fact]
    public void A_senha_longa_demais_e_recusada()
    {
        Assert.Equal("A senha pode ter no máximo 64 letras ou números.", RegraDaSenha.Problema(new string('a', 30) + new string('b', 35), DoAntonio));
    }
}
