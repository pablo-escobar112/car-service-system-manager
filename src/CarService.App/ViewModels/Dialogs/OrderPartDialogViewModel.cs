using CarService.App.Infrastructure;
using CarService.Contracts;
using CarService.Modules.Orders;

namespace CarService.App.ViewModels.Dialogs;

public sealed class OrderPartDialogViewModel(IServiceOrderService orders, Guid orderId, IReadOnlyList<PartDto> parts) : DialogViewModel
{
    private PartDto? part;
    private string quantity = "1";

    public override string Title => "Запчасть в заказ";

    public override string SubmitText => "Добавить";

    public IReadOnlyList<PartDto> Parts { get; } = parts;

    public PartDto? Part
    {
        get => part;
        set
        {
            if (SetProperty(ref part, value))
            {
                Raise(nameof(Hint));
            }
        }
    }

    public string Quantity
    {
        get => quantity;
        set => SetProperty(ref quantity, value);
    }

    public string Hint => Part is null
        ? string.Empty
        : $"{Formatting.Money(Part.Price)} за штуку, на складе {Part.Stock} шт.";

    protected override async Task<string?> SubmitAsync(CancellationToken cancellationToken)
    {
        if (Part is null)
        {
            return "Выберите запчасть";
        }

        if (!TryParseInt(Quantity, out var parsedQuantity))
        {
            return "Количество должно быть целым числом";
        }

        var result = await orders.AddPartAsync(orderId, new AddPartToOrderRequest(Part.Id, parsedQuantity, Part.Price), cancellationToken);
        return result.IsSuccess ? null : result.Error!.Message;
    }
}
