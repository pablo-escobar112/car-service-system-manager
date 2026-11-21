using System.Windows;
using CarService.App.ViewModels.Dialogs;
using CarService.App.Views;

namespace CarService.App.Infrastructure;

public interface IDialogService
{
    bool Show(DialogViewModel viewModel);
}

public sealed class DialogService : IDialogService
{
    public bool Show(DialogViewModel viewModel)
    {
        var window = new DialogWindow(viewModel)
        {
            Owner = Application.Current.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive) ?? Application.Current.MainWindow
        };
        return window.ShowDialog() == true;
    }
}
