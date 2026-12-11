using EscalaAvulsos.Dominio.Acessos;
using EscalaAvulsos.Dominio.Identificacao;
using EscalaAvulsos.Infraestrutura.Persistencia.Registros;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace EscalaAvulsos.Infraestrutura.Persistencia.Repositorios;

/// <summary>
/// Grava e lê os acessos, com concorrência otimista: duas tentativas de
/// entrar ao mesmo tempo, com a senha errada, contam as duas (ADR-0025).
/// </summary>
public sealed class RepositorioDeAcessos(ContextoDoBanco contexto)
{
    /// <summary>O acesso do login, como a pessoa digitou — sem diferença de maiúsculas nem de espaços nas pontas; nulo, se não há.</summary>
    public async Task<Versionado<Acesso>?> DoLogin(string login, CancellationToken cancelamento = default)
    {
        ArgumentNullException.ThrowIfNull(login);

        var normal = Acesso.Normalizar(login);
        var registro = await contexto.Acessos.AsNoTracking().SingleOrDefaultAsync(acesso => acesso.Login == normal, cancelamento);

        return registro is null ? null : new Versionado<Acesso>(registro.ParaAcesso(), registro.Versao);
    }

    /// <summary>O acesso do trabalhador da matrícula; nulo, se ele ainda não fez o primeiro acesso.</summary>
    public Task<Versionado<Acesso>?> DaMatricula(Matricula matricula, CancellationToken cancelamento = default)
    {
        ArgumentNullException.ThrowIfNull(matricula);

        return DoLogin(matricula.ToString(), cancelamento);
    }

    /// <returns>A versão gravada: 1.</returns>
    public async Task<int> Adicionar(Acesso acesso, CancellationToken cancelamento = default)
    {
        ArgumentNullException.ThrowIfNull(acesso);

        contexto.Acessos.Add(RegistroDeAcesso.De(acesso, versao: 1));

        try
        {
            await contexto.SaveChangesAsync(cancelamento);
        }
        catch (DbUpdateException erro) when (erro.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            throw new AgregadoJaExiste(
                acesso.Papel == PapelDoAcesso.Trabalhador
                    ? $"A matrícula {acesso.Login} já fez o primeiro acesso e tem senha. Se esqueceu a senha, peça ao escalador para liberar um novo primeiro acesso."
                    : $"O login {acesso.Login} já existe.",
                erro);
        }
        finally
        {
            contexto.ChangeTracker.Clear();
        }

        return 1;
    }

    /// <param name="versaoLida">A versão em que o acesso foi lido.</param>
    /// <returns>A versão nova.</returns>
    public async Task<int> Atualizar(Acesso acesso, int versaoLida, CancellationToken cancelamento = default)
    {
        ArgumentNullException.ThrowIfNull(acesso);

        var novo = RegistroDeAcesso.De(acesso, versaoLida + 1);
        var alteradas = await contexto.Acessos
            .Where(registro => registro.Id == novo.Id && registro.Versao == versaoLida)
            .ExecuteUpdateAsync(
                colunas => colunas
                    .SetProperty(registro => registro.Senha, novo.Senha)
                    .SetProperty(registro => registro.FalhasSeguidas, novo.FalhasSeguidas)
                    .SetProperty(registro => registro.BloqueadoAte, novo.BloqueadoAte)
                    .SetProperty(registro => registro.SenhaTrocadaEm, novo.SenhaTrocadaEm)
                    .SetProperty(registro => registro.UltimaEntradaEm, novo.UltimaEntradaEm)
                    .SetProperty(registro => registro.Versao, novo.Versao),
                cancelamento);

        return alteradas == 1
            ? novo.Versao
            : throw new ConflitoDeConcorrencia($"O {acesso} mudou depois de lido: leia de novo.");
    }

    /// <summary>
    /// Apaga o acesso do trabalhador, para ele fazer o primeiro acesso de novo
    /// — é o "esqueci a senha", pelo escalador.
    /// </summary>
    /// <returns>Se havia acesso para apagar.</returns>
    public async Task<bool> RemoverDaMatricula(Matricula matricula, CancellationToken cancelamento = default)
    {
        ArgumentNullException.ThrowIfNull(matricula);

        var login = matricula.ToString();

        return await contexto.Acessos.Where(registro => registro.Login == login).ExecuteDeleteAsync(cancelamento) == 1;
    }
}
