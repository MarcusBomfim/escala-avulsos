using EscalaAvulsos.Dominio.Comum;

namespace EscalaAvulsos.Dominio.Acessos;

/// <summary>A identidade de um acesso.</summary>
public sealed record AcessoId : Identificador
{
    public AcessoId(Guid valor)
        : base(valor)
    {
    }

    public static AcessoId Novo() => new(Guid.CreateVersion7());
}
