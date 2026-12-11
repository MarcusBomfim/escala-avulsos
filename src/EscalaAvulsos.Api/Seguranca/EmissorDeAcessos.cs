using System.Globalization;
using System.Security.Claims;
using EscalaAvulsos.Api.Hospedagem;
using EscalaAvulsos.Dominio.Acessos;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace EscalaAvulsos.Api.Seguranca;

/// <summary>O acesso emitido a quem entrou: o token e até quando ele vale.</summary>
public sealed record AcessoEmitido(string Token, DateTimeOffset VenceEm);

/// <summary>
/// Emite o token de quem entrou com a senha, com as mesmas reivindicações que
/// a API sempre leu — o papel, o nome e a matrícula ou o CNPJ —, assinado com
/// a chave com que ela confere os tokens (ADR-0025).
/// </summary>
/// <remarks>
/// <para>
/// A chave, o emissor e a audiência são os da configuração do JWT
/// (<c>Authentication:Schemes:Bearer</c>): quem emite e quem confere não
/// podem discordar. Sem chave simétrica — a API configurada para um provedor
/// de identidade de fora —, a entrada pela senha fica desligada, e os tokens
/// do provedor continuam valendo.
/// </para>
/// <para>
/// As datas do token são as do relógio do sistema, e não as do relógio da
/// API: quem confere a validade do token é o JwtBearer, pelo relógio do
/// sistema — mesmo no ensaio, em que o relógio da API anda para onde o teste
/// mandar.
/// </para>
/// </remarks>
internal sealed class EmissorDeAcessos(IOptionsMonitor<JwtBearerOptions> opcoes, ConfiguracaoDoAcesso configuracao)
{
    private readonly JsonWebTokenHandler _emissor = new();

    public AcessoEmitido Emitir(Acesso acesso)
    {
        ArgumentNullException.ThrowIfNull(acesso);

        var parametros = opcoes.Get(JwtBearerDefaults.AuthenticationScheme).TokenValidationParameters;
        var chave = parametros.IssuerSigningKey as SymmetricSecurityKey
            ?? parametros.IssuerSigningKeys?.OfType<SymmetricSecurityKey>().FirstOrDefault()
            ?? throw new EntradaPorSenhaDesligada("A entrada pela senha não está ligada neste servidor: entre pelo provedor de identidade.");
        var emissor = parametros.ValidIssuer ?? parametros.ValidIssuers?.FirstOrDefault()
            ?? throw new EntradaPorSenhaDesligada("Falta o emissor dos tokens na configuração do JWT.");
        var audiencia = parametros.ValidAudience ?? parametros.ValidAudiences?.FirstOrDefault()
            ?? throw new EntradaPorSenhaDesligada("Falta a audiência dos tokens na configuração do JWT.");

        var agora = TimeProvider.System.GetUtcNow();
        var venceEm = agora + (acesso.Papel == PapelDoAcesso.Trabalhador ? configuracao.ValidadeDoTrabalhador : configuracao.ValidadeDoQuadro);

        var token = _emissor.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = emissor,
            Audience = audiencia,
            Subject = new ClaimsIdentity(Reivindicacoes(acesso)),
            IssuedAt = agora.UtcDateTime,
            NotBefore = agora.UtcDateTime,
            Expires = venceEm.UtcDateTime,
            SigningCredentials = new SigningCredentials(chave, SecurityAlgorithms.HmacSha256),
        });

        return new AcessoEmitido(token, venceEm);
    }

    private static IEnumerable<Claim> Reivindicacoes(Acesso acesso)
    {
        yield return new Claim("sub", acesso.Login);
        yield return new Claim(Seguranca.Reivindicacoes.Nome, acesso.Nome);

        switch (acesso.Papel)
        {
            case PapelDoAcesso.Trabalhador:
                yield return new Claim(Seguranca.Reivindicacoes.Papel, Papeis.Trabalhador);
                yield return new Claim(Seguranca.Reivindicacoes.Matricula, acesso.Matricula!.Numero.ToString(CultureInfo.InvariantCulture));
                break;
            case PapelDoAcesso.Escalador:
                yield return new Claim(Seguranca.Reivindicacoes.Papel, Papeis.Escalador);
                break;
            case PapelDoAcesso.Operador:
                yield return new Claim(Seguranca.Reivindicacoes.Papel, Papeis.Operador);
                yield return new Claim(Seguranca.Reivindicacoes.Cnpj, acesso.Cnpj!.Formatado);
                break;
            default:
                throw new InvalidOperationException($"O papel {acesso.Papel} não tem token.");
        }
    }
}
