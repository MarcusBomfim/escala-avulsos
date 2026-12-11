using EscalaAvulsos.Api.Hospedagem;
using EscalaAvulsos.Infraestrutura.Avisos;

// `dotnet run --project src/EscalaAvulsos.Api -- chaves-vapid`: o par de chaves do push, para a configuração Avisos:Push (ADR-0020).
if (args is ["chaves-vapid"])
{
    var chaves = ChavesVapid.Gerar();
    Console.WriteLine($"Avisos__Push__ChavePublica={chaves.PublicaEmBase64Url}");
    Console.WriteLine($"Avisos__Push__ChavePrivada={chaves.PrivadaEmBase64Url}");

    return 0;
}

// `demonstracao` e `criar-acesso`: rodam contra o banco da configuração, e saem (ADR-0025, ADR-0027).
var (comando, configuracao) = ComandosDaApi.Separar(args);

var builder = WebApplication.CreateBuilder(configuracao);
builder.AdicionarApi();

var app = builder.Build();

if (comando.Length > 0)
{
    return await ComandosDaApi.Rodar(app, comando);
}

app.UsarApi();

await app.RunAsync();

return 0;
