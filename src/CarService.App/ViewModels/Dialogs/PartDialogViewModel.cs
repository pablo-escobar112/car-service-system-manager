using CarService.Contracts;
using CarService.Modules.Parts;

namespace CarService.App.ViewModels.Dialogs;

public sealed class PartDialogViewModel(IPartService service, PartDto? existing = null) : DialogViewModel
{
    private string article = existing?.Article ?? string.Empty;
    private string name = existing?.Name ?? string.Empty;
    private string price = existing?.Price.ToString("0.##") ?? string.Empty;
    private string stock = existing?.Stock.ToString() ?? "0";
    private string minStock = existing?.MinStock.ToString() ?? "0";

    public override string Title => existing is null ? "Новая запчасть" : "Карточка запчасти";

    public string Article
    {
        get => article;
        set => SetProperty(ref article, value);
    }

    public string Name
    {
        get => name;
        set => SetProperty(ref name, value);
    }

    public string Price
    {
        get => price;
        set => SetProperty(ref price, value);
    }

    public string Stock
    {
        get => stock;
        set => SetProperty(ref stock, value);
    }

    public string MinStock
    {
        get => minStock;
        set => SetProperty(ref minStock, value);
    }

    protected override async Task<string?> SubmitAsync(CancellationToken cancellationToken)
    {
        if (!TryParseDecimal(Price, out var parsedPrice))
        {
            return "Цена должна быть числом";
        }

        if (!TryParseInt(Stock, out var parsedStock) || !TryParseInt(MinStock, out var parsedMin))
        {
            return "Остаток и минимальный остаток должны быть целыми числами";
        }

        var request = new SavePartRequest(Article, Name, parsedPrice, parsedStock, parsedMin);
        var result = existing is null
            ? await service.CreateAsync(request, cancellationToken)
            : await service.UpdateAsync(existing.Id, request, cancellationToken);
        return result.IsSuccess ? null : result.Error!.Message;
    }
}
