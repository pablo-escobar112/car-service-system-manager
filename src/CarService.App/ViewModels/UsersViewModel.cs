using System.Collections.ObjectModel;
using System.Windows.Input;
using CarService.App.Infrastructure;
using CarService.App.ViewModels.Dialogs;
using CarService.Contracts;
using CarService.Modules.Users;

namespace CarService.App.ViewModels;

public sealed class UsersViewModel : PageViewModel
{
    private readonly IUserService service;
    private readonly IDialogService dialogs;
    private UserDto? selected;

    public UsersViewModel(IUserService service, IDialogService dialogs)
    {
        this.service = service;
        this.dialogs = dialogs;
        AddCommand = new AsyncRelayCommand(AddAsync);
        ToggleActiveCommand = new AsyncRelayCommand(ToggleActiveAsync, () => selected is not null);
    }

    public override string Title => "Сотрудники";

    public ObservableCollection<UserDto> Items { get; } = [];

    public ICommand AddCommand { get; }
    public ICommand ToggleActiveCommand { get; }

    public UserDto? Selected
    {
        get => selected;
        set
        {
            if (SetProperty(ref selected, value))
            {
                Raise(nameof(ToggleText));
            }
        }
    }

    public string ToggleText => selected is { IsActive: false } ? "Включить доступ" : "Отключить доступ";

    public override Task LoadAsync() => RunAsync(async () =>
    {
        IsLoading = true;
        try
        {
            var list = await service.ListAsync(Token);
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
        if (dialogs.Show(new UserDialogViewModel(service)))
        {
            await LoadAsync();
        }
    });

    private Task ToggleActiveAsync() => RunAsync(async () =>
    {
        if (selected is null)
        {
            return;
        }

        var result = await service.SetActiveAsync(selected.Id, !selected.IsActive, Token);
        if (!result.IsSuccess)
        {
            ErrorMessage = result.Error!.Message;
            return;
        }

        await LoadAsync();
    });
}
