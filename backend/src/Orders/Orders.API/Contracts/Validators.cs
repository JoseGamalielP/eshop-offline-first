using FluentValidation;

namespace Orders.API.Contracts;

public sealed class CreateOrderRequestValidator : AbstractValidator<CreateOrderRequest>
{
    public CreateOrderRequestValidator()
    {
        RuleFor(x => x.CustomerId).NotEmpty().MaximumLength(100);
        RuleFor(x => x.BasketId).NotEmpty().MaximumLength(100);
        RuleFor(x => x.CustomerName).MaximumLength(120);
    }
}

public sealed class ChangeOrderStatusRequestValidator : AbstractValidator<ChangeOrderStatusRequest>
{
    public ChangeOrderStatusRequestValidator()
    {
        RuleFor(x => x.Status).NotEmpty().Must(x => Enum.TryParse<Domain.OrderStatus>(x, true, out _))
            .WithMessage("El estado solicitado no es valido.");
    }
}
