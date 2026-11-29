using CarService.Contracts;
using CarService.Modules.Orders;

namespace CarService.App.ViewModels.Dialogs;

public sealed class WorkDialogViewModel(IServiceOrderService orders, Guid orderId) : DialogViewModel
{
    private string name = string.Empty;
    private string description = string.Empty;
    private string price = string.Empty;

    public override string Title => "Новая работа";

    public override string SubmitText => "Добавить";

    public string Name
    {
        get => name;
        set => SetProperty(ref name, value);
    }

    public string Description
    {
        get => description;
        set => SetProperty(ref description, value);
    }

    public string Price
    {
        get => price;
        set => SetProperty(ref price, value);
    }

    protected override async Task<string?> SubmitAsync(CancellationToken cancellationToken)
    {
        if (!TryParseDecimal(Price, out var parsedPrice))
        {
            return "Стоимость должна быть числом";
        }

        var result = await orders.AddWorkAsync(orderId, new AddWorkItemRequest(Name, Description, parsedPrice), cancellationToken);
        return result.IsSuccess ? null : result.Error!.Message;
    }
}
