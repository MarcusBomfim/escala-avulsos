namespace EscalaAvulsos.Dominio.Acessos;

/// <summary>Quem entra com o acesso: o trabalhador, alguém do órgão gestor ou um operador portuário.</summary>
public enum PapelDoAcesso
{
    /// <summary>O trabalhador avulso, que entra pela matrícula.</summary>
    Trabalhador,

    /// <summary>Quem faz a escala, no órgão gestor.</summary>
    Escalador,

    /// <summary>O operador portuário, que pede a mão de obra.</summary>
    Operador,
}
