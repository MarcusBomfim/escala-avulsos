using System.Globalization;
using EscalaAvulsos.Api.Rotina;
using EscalaAvulsos.Dominio.Acessos;
using EscalaAvulsos.Dominio.Comum;
using EscalaAvulsos.Dominio.Escalacoes;
using EscalaAvulsos.Dominio.Identificacao;
using EscalaAvulsos.Dominio.Requisicoes;
using EscalaAvulsos.Dominio.Trabalhadores;
using EscalaAvulsos.Infraestrutura.Persistencia;
using EscalaAvulsos.Infraestrutura.Persistencia.Repositorios;

namespace EscalaAvulsos.Api.Hospedagem;

/// <summary>O que a demonstração criou, e os acessos para entrar nela.</summary>
public sealed record DemonstracaoMontada(
    int Trabalhadores,
    int Escalacoes,
    int Requisicoes,
    int Habilitacoes,
    IReadOnlyList<(string Login, string Senha, string Quem)> Acessos,
    IReadOnlyList<(int Matricula, string Nome, string Cpf, string Funcoes)> ParaOPrimeiroAcesso);

/// <summary>
/// Um porto de mentira para ver a escala funcionando (ADR-0027): a estiva com
/// sessenta registrados e doze cadastrados, três operadores com seus navios,
/// as escalações de cada período dos próximos dias, as requisições de cada
/// uma, e os outros trabalhadores habilitados onde a janela já abriu — para
/// quem entra ver escalas abertas de verdade, com fila.
/// </summary>
/// <remarks>
/// <para>
/// Os nomes, os CPFs, os CNPJs e os navios são inventados; os documentos só
/// passam nas contas dos dígitos verificadores. Rodar de novo não duplica:
/// quem já existe fica como está, e as requisições só entram nos períodos
/// que ainda não têm nenhuma.
/// </para>
/// <para>
/// O sorteio tem semente fixa: a mesma demonstração, no mesmo dia, sai igual.
/// </para>
/// </remarks>
internal static class PortoDeDemonstracao
{
    private static readonly Funcao Estivador = new(Categoria.Estiva, "Estivador");

    private static readonly Funcao Sinaleiro = new(Categoria.Estiva, "Sinaleiro");

    private static readonly Funcao Contramestre = new(Categoria.Estiva, "Contramestre de terno");

    private static readonly Funcao Guindasteiro = new(Categoria.Estiva, "Operador de guindaste de bordo");

    private static readonly string[] Nomes =
    [
        "Antônio", "Benedito", "Carlos", "Dirceu", "Edson", "Francisco", "Geraldo", "Hélio", "Isaías", "Jorge",
        "José", "Luiz", "Manoel", "Nelson", "Osvaldo", "Paulo", "Raimundo", "Sebastião", "Valdir", "Wilson",
    ];

    private static readonly string[] Sobrenomes =
    [
        "Ferreira", "Lima", "Mota", "Alves", "Prado", "Souza", "Nunes", "Barros", "Cardoso", "Teixeira",
        "Ribeiro", "Moreira", "Campos", "Pires", "Rocha", "Siqueira", "Matos", "Dias", "Araújo", "Freitas",
    ];

    private static readonly (string Nome, string Raiz, string Login)[] Operadores =
    [
        ("Cais Forte Operações Portuárias", "112223330001", "cais-forte"),
        ("Maré Alta Logística Portuária", "456789120001", "mare-alta"),
        ("Ponte Sul Terminais", "778899660001", "ponte-sul"),
    ];

    private static readonly (string Nome, string Imo6)[] Navios =
    [
        ("Atlântico Sul", "987654"), ("Serra do Mar", "912345"), ("Cabo Verde Express", "934567"),
        ("Ilha Bela", "945678"), ("Rio Paraná", "956789"), ("Baía de Todos", "967890"),
    ];

    private static readonly LocalDaOperacao[] Locais =
    [
        new("Terminal Cais Leste", "4"), new("Terminal Cais Oeste", "2"), new("Terminal da Barra", "7"), new("Terminal Ilha Norte", "1"),
    ];

    public static async Task<DemonstracaoMontada> Montar(IServiceProvider servicos, CancellationToken cancelamento = default)
    {
        var relogio = servicos.GetRequiredService<TimeProvider>();
        var agora = relogio.GetUtcNow();
        var hoje = DateOnly.FromDateTime(HorarioDoPorto.Local(agora));

        await using var escopo = servicos.CreateAsyncScope();
        var trabalhadores = escopo.ServiceProvider.GetRequiredService<RepositorioDeTrabalhadores>();
        var acessos = escopo.ServiceProvider.GetRequiredService<RepositorioDeAcessos>();

        var gente = await Cadastrar(trabalhadores, hoje, cancelamento);
        var contas = await CriarAcessos(acessos, agora, cancelamento);
        var abertas = await servicos.GetRequiredService<RotinaDoPorto>().AbrirAsEscalacoes(cancelamento);
        var (requisicoes, habilitacoes) = await Movimentar(servicos, gente, agora, cancelamento);

        var paraOPrimeiro = Reservados(gente)
            .Select(trabalhador => (
                trabalhador.Matricula.Numero,
                trabalhador.Nome,
                trabalhador.Cpf.Formatado,
                string.Join(", ", trabalhador.Qualificacoes.Select(qualificacao => qualificacao.Funcao.NaFrase))))
            .ToList();

        return new DemonstracaoMontada(gente.Count, abertas, requisicoes, habilitacoes, contas, paraOPrimeiro);
    }

    /// <summary>Os estivadores: 4101 a 4160 registrados, 5301 a 5312 cadastrados. Quem já existe fica como está.</summary>
    private static async Task<List<Trabalhador>> Cadastrar(RepositorioDeTrabalhadores repositorio, DateOnly hoje, CancellationToken cancelamento)
    {
        var sorteio = new Random(2026);
        var gente = new List<Trabalhador>();
        var matriculas = Enumerable.Range(4101, 60).Select(numero => (numero, Inscricao.Registrado))
            .Concat(Enumerable.Range(5301, 12).Select(numero => (numero, Inscricao.Cadastrado)));

        foreach (var (numero, inscricao) in matriculas)
        {
            var matricula = Matricula.De(numero);
            var nome = $"{Nomes[sorteio.Next(Nomes.Length)]} {Sobrenomes[sorteio.Next(Sobrenomes.Length)]}";
            var funcoes = Sortear(sorteio);

            if (await repositorio.ObterPelaMatricula(matricula, cancelamento) is { } existente)
            {
                gente.Add(existente.Agregado);

                continue;
            }

            var trabalhador = new Trabalhador(new DadosDoTrabalhador(matricula, nome, CpfDaMatricula(numero), Categoria.Estiva, inscricao));

            foreach (var funcao in funcoes)
            {
                trabalhador.Qualificar(funcao, new DateOnly(2001 + (numero % 20), 3, 1));
            }

            trabalhador.RegistrarAso(new Aso(hoje.AddMonths(-2), hoje.AddMonths(10)));
            await repositorio.Adicionar(trabalhador, cancelamento);
            gente.Add(trabalhador);
        }

        return gente;
    }

    /// <summary>Todo mundo é estivador; um em quatro também é sinaleiro, e um em seis contramestre ou guindasteiro.</summary>
    private static List<Funcao> Sortear(Random sorteio)
    {
        var funcoes = new List<Funcao> { Estivador };

        if (sorteio.Next(4) == 0)
        {
            funcoes.Add(Sinaleiro);
        }

        if (sorteio.Next(6) == 0)
        {
            funcoes.Add(Contramestre);
        }

        if (sorteio.Next(6) == 0)
        {
            funcoes.Add(Guindasteiro);
        }

        return funcoes;
    }

    /// <summary>O escalador e os três operadores, com uma senha sorteada para cada — mostrada uma vez só, no fim.</summary>
    private static async Task<List<(string Login, string Senha, string Quem)>> CriarAcessos(RepositorioDeAcessos acessos, DateTimeOffset agora, CancellationToken cancelamento)
    {
        var contas = new List<(string Login, string Senha, string Quem)>();

        async Task Criar(Func<string, Acesso> novo, string login, string quem)
        {
            if (await acessos.DoLogin(login, cancelamento) is not null)
            {
                contas.Add((login, "(já existia: a senha continua a mesma)", quem));

                return;
            }

            var senha = SenhaSorteada();
            await acessos.Adicionar(novo(senha), cancelamento);
            contas.Add((login, senha, quem));
        }

        await Criar(senha => Acesso.DoEscalador("escalador", "Escala do dia", senha, agora), "escalador", "o escalador, que vê o quadro");

        foreach (var (nome, raiz, login) in Operadores)
        {
            var operador = new OperadorPortuario(nome, Cnpj.De(ComVerificadores(raiz)));
            await Criar(senha => Acesso.DoOperador(login, operador, senha, agora), login, $"o operador {nome}");
        }

        return contas;
    }

    /// <summary>
    /// Para cada período aberto ainda no prazo das requisições e sem nenhuma:
    /// de um a três navios, com um ou dois ternos. Onde a janela já abriu,
    /// sete em cada dez trabalhadores se habilitam.
    /// </summary>
    private static async Task<(int Requisicoes, int Habilitacoes)> Movimentar(IServiceProvider servicos, List<Trabalhador> gente, DateTimeOffset agora, CancellationToken cancelamento)
    {
        await using var escopo = servicos.CreateAsyncScope();
        var escalacoes = escopo.ServiceProvider.GetRequiredService<RepositorioDeEscalacoes>();
        var requisicoes = escopo.ServiceProvider.GetRequiredService<RepositorioDeRequisicoes>();
        var (novasRequisicoes, novasHabilitacoes) = (0, 0);

        foreach (var escalacao in await escalacoes.DaCategoriaQueComecamDepoisDe(Categoria.Estiva, agora, cancelamento))
        {
            var sorteio = new Random(escalacao.Periodo.Inicio.ToUnixTimeSeconds().GetHashCode());

            if (agora <= escalacao.PrazoDasRequisicoes && (await requisicoes.DoPeriodo(Categoria.Estiva, escalacao.Periodo, cancelamento)).Count == 0)
            {
                foreach (var navio in Enumerable.Range(0, sorteio.Next(1, 4)))
                {
                    var (nomeDoOperador, raiz, _) = Operadores[sorteio.Next(Operadores.Length)];
                    var (nomeDoNavio, imo6) = Navios[(navio + sorteio.Next(Navios.Length)) % Navios.Length];
                    var dados = new DadosDaRequisicao(
                        new OperadorPortuario(nomeDoOperador, Cnpj.De(ComVerificadores(raiz))),
                        new Navio(nomeDoNavio, NumeroImo.De(ImoComVerificador(imo6))),
                        Locais[(navio + sorteio.Next(Locais.Length)) % Locais.Length],
                        escalacao.Periodo);
                    var ternos = Enumerable.Range(0, sorteio.Next(1, 3)).Select(IReadOnlyList<VagasDaFuncao> (_) => Terno(sorteio)).ToList();

                    await requisicoes.Adicionar(new Requisicao(dados, ternos, agora), cancelamento);
                    novasRequisicoes++;
                }
            }

            if (!escalacao.HabilitacaoAbertaEm(agora) || escalacao.Habilitacoes.Count > 0)
            {
                continue;
            }

            var lida = (await escalacoes.Da(Categoria.Estiva, escalacao.Periodo, cancelamento))!;

            foreach (var trabalhador in gente.Except(Reservados(gente)).Where(_ => sorteio.Next(10) < 7))
            {
                var funcoes = trabalhador.Qualificacoes.Select(qualificacao => qualificacao.Funcao).Where(funcao => funcao == Estivador || sorteio.Next(3) > 0).ToList();
                lida.Agregado.Habilitar(trabalhador, funcoes, agora);
                novasHabilitacoes++;
            }

            await escalacoes.Atualizar(lida.Agregado, lida.Versao, cancelamento);
        }

        return (novasRequisicoes, novasHabilitacoes);
    }

    /// <summary>
    /// Os três primeiros registrados: nunca se habilitam sozinhos, para quem
    /// entra com eles se habilitar com as próprias mãos.
    /// </summary>
    private static IEnumerable<Trabalhador> Reservados(IEnumerable<Trabalhador> gente) =>
        gente.Where(trabalhador => trabalhador.Inscricao == Inscricao.Registrado).Take(3);

    /// <summary>Um terno: um contramestre, um sinaleiro, às vezes um guindasteiro, e de quatro a oito estivadores.</summary>
    private static List<VagasDaFuncao> Terno(Random sorteio)
    {
        var vagas = new List<VagasDaFuncao> { new(Contramestre, 1), new(Sinaleiro, 1) };

        if (sorteio.Next(2) == 0)
        {
            vagas.Add(new VagasDaFuncao(Guindasteiro, 1));
        }

        vagas.Add(new VagasDaFuncao(Estivador, sorteio.Next(4, 9)));

        return vagas;
    }

    /// <summary>O CPF inventado da matrícula — o mesmo dos testes: 529.98x.xxx-xx, com os dígitos que conferem.</summary>
    private static Cpf CpfDaMatricula(int matricula)
    {
        var digitos = (529_980_000 + matricula).ToString(CultureInfo.InvariantCulture);

        foreach (var peso in (int[])[10, 11])
        {
            var soma = digitos.Select((digito, posicao) => (digito - '0') * (peso - posicao)).Sum();
            var resto = soma % 11;
            digitos += resto < 2 ? '0' : (char)('0' + (11 - resto));
        }

        return Cpf.De(digitos);
    }

    private static string ComVerificadores(string doze)
    {
        var numero = doze;

        foreach (var pesos in (int[][])[[5, 4, 3, 2, 9, 8, 7, 6, 5, 4, 3, 2], [6, 5, 4, 3, 2, 9, 8, 7, 6, 5, 4, 3, 2]])
        {
            var resto = numero.Select((digito, posicao) => (digito - '0') * pesos[posicao]).Sum() % 11;
            numero += resto < 2 ? '0' : (char)('0' + (11 - resto));
        }

        return numero;
    }

    private static string ImoComVerificador(string seis) =>
        seis + (char)('0' + (seis.Select((digito, posicao) => (digito - '0') * (7 - posicao)).Sum() % 10));

    /// <summary>Dez letras e números fáceis de ler — sem 0 e O, 1 e l.</summary>
    private static string SenhaSorteada()
    {
        const string Caracteres = "abcdefghijkmnpqrstuvwxyz23456789";

        return string.Create(10, Caracteres, (destino, caracteres) =>
        {
            for (var i = 0; i < destino.Length; i++)
            {
                destino[i] = caracteres[System.Security.Cryptography.RandomNumberGenerator.GetInt32(caracteres.Length)];
            }
        });
    }
}
