namespace Catalog.API.Models.Products.CreateProduct
{
    public record CreateProductCommand(string? ClientId, string Name, string Description,List<string> Category,string ImagesFiles,decimal Price)
        : ICommand<CreateProductResult>;
    public record CreateProductResult(Guid Id);
    internal class CreateProductCommandHandler(IDocumentSession documentSession): ICommandHandler<CreateProductCommand, CreateProductResult>
    {
        public async Task<CreateProductResult> Handle(CreateProductCommand request,CancellationToken cancellationToken)
        {
            if (!string.IsNullOrWhiteSpace(request.ClientId))
            {
                var existing = await documentSession.Query<Product>()
                    .FirstOrDefaultAsync(p => p.ClientId == request.ClientId, cancellationToken);

                if (existing is not null)
                    return new CreateProductResult(existing.Id);
            }

            Product product = new Product
            {
                ClientId = request.ClientId,
                Name = request.Name,
                Descripcion = request.Description,
                Category = request.Category,
                ImageFiles = request.ImagesFiles,
                Price = request.Price
            };
            documentSession.Store(product);
            await documentSession.SaveChangesAsync(cancellationToken);
            return new CreateProductResult(product.Id);
        }
    }

}
