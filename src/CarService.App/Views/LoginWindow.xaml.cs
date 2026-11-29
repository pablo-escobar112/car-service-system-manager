using System.Windows;
using System.Windows.Controls;
using CarService.App.ViewModels;

namespace CarService.App.Views;

public partial class LoginWindow : Window
{
    private readonly LoginViewModel viewModel;

    public LoginWindow(LoginViewModel viewModel)
    {
        this.viewModel = viewModel;
        InitializeComponent();
        DataContext = viewModel;
        Loaded += (_, _) => LoginBox.Focus();
    }

    private void OnPasswordChanged(object sender, RoutedEventArgs e)
    {
        viewModel.Password = ((PasswordBox)sender).Password;
    }
}
