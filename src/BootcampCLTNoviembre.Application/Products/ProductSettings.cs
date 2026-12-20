namespace BootcampCLTNoviembre.Application.Products;

/// <summary>Configuracion de negocio que puede cambiar entre entornos.</summary>
public sealed record ProductSettings(int MinimumStock)
{
    public const string SectionName = "ProductSettings";
    public const int DefaultMinimumStock = 1;
}

