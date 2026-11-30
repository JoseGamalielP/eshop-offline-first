using Basket.API.Data;
using Basket.API.Models;
using FluentValidation;

namespace Basket.API.Basket.StoreBasket
{
    public record StoreBasketCommand(ShoppingCart Cart) : ICommand<StoreBasketResult>;
    public record StoreBasketResult(string UserName);
    public class StoreBasketCommandvalidator : AbstractValidator<StoreBasketCommand>
    {
        public StoreBasketCommandvalidator()
        {
            RuleFor(x => x.Cart).NotNull().WithMessage("El Carrito no puede ser nulo.");
            When(x => x.Cart is not null, () =>
            {
                RuleFor(x => x.Cart.UserName).NotEmpty().WithMessage("El nombre del usuario es requerido.");
                RuleFor(x => x.Cart.Items).NotNull().NotEmpty().WithMessage("El carrito debe contener al menos un producto.");
                RuleForEach(x => x.Cart.Items).ChildRules(item =>
                {
                    item.RuleFor(x => x.Quantity).GreaterThan(0).WithMessage("La cantidad debe ser mayor que cero.");
                    item.RuleFor(x => x.Price).GreaterThanOrEqualTo(0).WithMessage("El precio debe ser mayor o igual que cero.");
                    item.RuleFor(x => x.ProductId).NotEqual(Guid.Empty).WithMessage("El identificador del producto debe ser valido.");
                });
            });
        }
    }

    public class StoreBasketCommandHandler(IBasketRepository repository)
        : ICommandHandler<StoreBasketCommand, StoreBasketResult>
    {
        public async Task<StoreBasketResult> Handle(StoreBasketCommand command, CancellationToken cancellationToken)
        {
            ShoppingCart cart = command.Cart;
            await repository.StoreBasket(cart, cancellationToken);
            return new StoreBasketResult(cart.UserName);
        }
    }
}
