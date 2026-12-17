using System.Windows;

namespace LzsCover.App.Views;

public partial class FunctionsWindow : Window
{
    public FunctionsWindow()
    {
        InitializeComponent();
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
