using CarService.App.ViewModels.Dialogs;
using System.Windows.Controls;

namespace CarService.App.Views.Dialogs;

public partial class UserDialogView : UserControl
{
    public UserDialogView()
    {
        InitializeComponent();
    }

    private void OnPasswordChanged(object sender, System.Windows.RoutedEventArgs e)
    {
        if (DataContext is UserDialogViewModel viewModel && sender is PasswordBox box)
        {
            viewModel.Password = box.Password;
        }
    }
}
