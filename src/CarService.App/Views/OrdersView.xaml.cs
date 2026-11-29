using System.Windows;
using System.Windows.Controls;
using CarService.App.ViewModels;

namespace CarService.App.Views;

public partial class OrdersView : UserControl
{
    public OrdersView()
    {
        InitializeComponent();
    }

    private void OnFilterClick(object sender, RoutedEventArgs e)
    {
        if (sender is RadioButton { DataContext: StatusFilter filter } && DataContext is OrdersViewModel viewModel)
        {
            viewModel.SelectedFilter = filter;
        }
    }
}
