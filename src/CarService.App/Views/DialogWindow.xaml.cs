using System.Windows;
using CarService.App.ViewModels.Dialogs;

namespace CarService.App.Views;

public partial class DialogWindow : Window
{
    public DialogWindow(DialogViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        if (viewModel.IsDangerous)
        {
            SubmitButton.Style = (Style)FindResource("Button.Danger");
        }
        viewModel.CloseRequested += result => DialogResult = result;
    }
}
