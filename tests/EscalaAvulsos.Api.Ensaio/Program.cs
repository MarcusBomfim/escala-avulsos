using EscalaAvulsos.Api.Ensaio;
using EscalaAvulsos.Api.Hospedagem;
using EscalaAvulsos.Dominio.Acessos;
using EscalaAvulsos.Infraestrutura.Persistencia;
using EscalaAvulsos.Infraestrutura.Persistencia.Repositorios;
using Microsoft.EntityFrameworkCore;

// A API do ensaio (ADR-0018): a mesma API, com o relógio do teste no lugar
// do relógio do sistema, e o banco apagado e migrado a cada subida. A
// configuração é a da API — o appsettings.json dela vem junto na
// compilação —, e o que muda no ensaio chega por variável de ambiente.
var builder = WebApplication.CreateBuilder(new WebApplicationOptions
{
    Args = args,
    ContentRootPath = AppContext.BaseDirectory,
});
builder.Services.AddSingleton<RelogioDoEnsaio>();
builder.Services.AddSingleton<TimeProvider>(servicos => servicos.GetRequiredService<RelogioDoEnsaio>());
builder.AdicionarApi();

var app = builder.Build();

await using (var escopo = app.Services.CreateAsyncScope())
{
    var banco = escopo.ServiceProvider.GetRequiredService<ContextoDoBanco>().Database;
    await banco.EnsureDeletedAsync();
    await banco.MigrateAsync();
}

// O escalador entrando pela tela, como entraria de verdade (ADR-0025): com
// Ensaio:SenhaDoEscalador, o acesso "escalador" nasce com essa senha.
if (app.Configuration["Ensaio:SenhaDoEscalador"] is { Length: > 0 } senhaDoEscalador)
{
    await using var escopo = app.Services.CreateAsyncScope();
    await escopo.ServiceProvider.GetRequiredService<RepositorioDeAcessos>().Adicionar(
        Acesso.DoEscalador("escalador", "Escala do dia", senhaDoEscalador, DateTimeOffset.UtcNow));
}

// Para ver o porto andando, sem montar nada à mão (ADR-0027): com
// Ensaio:ArquivoDaDemonstracao, o porto de demonstração entra no banco recém
// migrado, e os acessos dele vão para esse arquivo — fora do repositório.
if (app.Configuration["Ensaio:ArquivoDaDemonstracao"] is { Length: > 0 } arquivo)
{
    var montada = await PortoDeDemonstracao.Montar(app.Services);
    await File.WriteAllTextAsync(arquivo, ComandosDaApi.Descrever(montada));
}

app.UsarApi();

// Só aqui, e sem token: o teste diz que horas são, no porto e na API.
app.MapPut("/ensaio/relogio", (AcertoDoRelogio acerto, RelogioDoEnsaio relogio) =>
{
    relogio.Acertar(acerto.Agora);

    return TypedResults.NoContent();
}).AllowAnonymous().ExcludeFromDescription();

// O porto de demonstração na hora que quem prepara um teste escolhe: depois
// de montar o período do teste, para a demonstração não pedir gente nele.
// Devolve o texto com os acessos, que só aparecem agora.
app.MapPost("/ensaio/demonstracao", async (IServiceProvider servicos) =>
    TypedResults.Text(ComandosDaApi.Descrever(await PortoDeDemonstracao.Montar(servicos))))
    .AllowAnonymous()
    .ExcludeFromDescription();

await app.RunAsync();

internal sealed record AcertoDoRelogio(DateTimeOffset Agora);
