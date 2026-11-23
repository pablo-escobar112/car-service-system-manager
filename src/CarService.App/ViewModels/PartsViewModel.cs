using System.Collections.ObjectModel;
using System.Windows.Input;
using CarService.App.Infrastructure;
using CarService.App.ViewModels.Dialogs;
using CarService.Contracts;
using CarService.Modules.Common;
using CarService.Modules.Parts;

namespace CarService.App.ViewModels;

public sealed class PartsViewModel : PageViewModel
{
    private readonly IPartService service;
    private readonly ISessionContext session;
    private readonly IDialogService dialogs;
    private string search = string.Empty;
    private bool onlyLowStock;
    private PartDto? selected;
    private int version;

    public PartsViewModel(IPartService service, ISessionContext session, IDialogService dialogs)
    {
        this.service = service;
        this.session = session;
        this.dialogs = dialogs;
        AddCommand = new AsyncRelayCommand(AddAsync);
        EditCommand = new AsyncRelayCommand(EditAsync, () => selected is not null);
        DeleteCommand = new AsyncRelayCommand(DeleteAsync, () => selected is not null && IsAdministrator);
    }

    public override string Title => "Запчасти";

    public ObservableCollection<PartDto> Items { get; } = [];

    public ICommand AddCommand { get; }
    public ICommand EditCommand { get; }
    public ICommand DeleteCommand { get; }

    public bool IsAdministrator => session.IsAdministrator;

    public string Search
    {
        get => search;
        set
        {
            if (SetProperty(ref search, value))
            {
                _ = LoadAsync();
            }
        }
    }

    public bool OnlyLowStock
    {
        get => onlyLowStock;
        set
        {
            if (SetProperty(ref onlyLowStock, value))
            {
                _ = LoadAsync();
            }
        }
    }

    public PartDto? Selected
    {
        get => selected;
        set => SetProperty(ref selected, value);
    }

    public override Task LoadAsync() => RunAsync(async () =>
    {
        var current = ++version;
        IsLoading = true;
        try
        {
            var list = await service.ListAsync(Search, OnlyLowStock, Token);
            if (current != version)
            {
                return;
            }

            Items.Clear();
            foreach (var item in list)
            {
                Items.Add(item);
            }
        }
        finally
        {
            IsLoading = false;
        }
    });

    private Task AddAsync() => RunAsync(async () =>
    {
        if (dialogs.Show(new PartDialogViewModel(service)))
        {
            await LoadAsync();
        }
    });

    private Task EditAsync() => RunAsync(async () =>
    {
        if (selected is not null && dialogs.Show(new PartDialogViewModel(service, selected)))
        {
            await LoadAsync();
        }
    });

    private Task DeleteAsync() => RunAsync(async () =>
    {
        if (selected is null)
        {
            return;
        }

        var confirm = new ConfirmDialogViewModel("Удаление запчасти", $"Удалить запчасть «{selected.Name}»?", "Удалить", true);
        if (!dialogs.Show(confirm))
        {
            return;
        }

        var result = await service.DeleteAsync(selected.Id, Token);
        if (!result.IsSuccess)
        {
            ErrorMessage = result.Error!.Message;
            return;
        }

        await LoadAsync();
    });
}
