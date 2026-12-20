using BootcampCLTNoviembre.Application.Abstractions.Messaging;
using BootcampCLTNoviembre.Domain.Products;
using FluentValidation;
using Microsoft.Extensions.Logging;

namespace BootcampCLTNoviembre.Application.Products.Commands.CreateProduct;

public sealed record CreateProductCommand(string Name, string? Description, decimal Price, int Stock)
    : ICommand<ProductResponse>;

/// <summary>Validacion de formato (400). Se ejecuta automaticamente en el ValidationBehavior.</summary>
internal sealed class CreateProductCommandValidator : AbstractValidator<CreateProductCommand>
{
    public CreateProductCommandValidator(ProductSettings settings)
    {
        RuleFor(x => x.Name).ValidName();
        RuleFor(x => x.Description).ValidDescription();
        RuleFor(x => x.Price).ValidPrice();
        RuleFor(x => x.Stock).ValidStock(settings.MinimumStock);
    }
}

internal sealed class CreateProductCommandHandler(
    IProductRepository repository,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider,
    ILogger<CreateProductCommandHandler> logger) : ICommandHandler<CreateProductCommand, ProductResponse>
{
    public async Task<ProductResponse> Handle(CreateProductCommand command, CancellationToken ct)
    {
        await repository.EnsureUniqueNameAsync(command.Name, excludeId: null, ct);

        var product = Product.Create(
            command.Name, command.Description, command.Price, command.Stock,
            timeProvider.GetUtcNow().UtcDateTime);

        repository.Add(product);
        await unitOfWork.SaveChangesAsync(ct); // INSERT ... Retorna el id (IDENTITY de PostgreSQL)
        logger.LogInformation("Producto creado {ProductId} {ProductName} (stock {Stock}, precio {Price})",
            product.Id, product.Name, product.Stock, product.Price);

        return product.ToResponse();
    }
}
