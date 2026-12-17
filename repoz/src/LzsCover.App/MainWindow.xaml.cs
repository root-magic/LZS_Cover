namespace LzsCover.App;

using System.ComponentModel;
using System.Windows;
using LzsCover.App.Controls;
using LzsCover.App.ViewModels;
using LzsCover.App.Views;

public partial class MainWindow : Window
{
    private MainViewModel? _viewModel;

    public MainWindow()
    {
        InitializeComponent();
        // Keep the title bar and resize edges inside the available desktop.
        Width = Math.Max(MinWidth, Math.Min(Width, SystemParameters.WorkArea.Width - 24));
        Height = Math.Max(MinHeight, Math.Min(Height, SystemParameters.WorkArea.Height - 24));
        DataContextChanged += (_, _) => AttachViewModel();
        Loaded += (_, _) => UpdateCellSize();
    }

    private void CloseWindow_Click(object sender, RoutedEventArgs e) => Close();

    private void ToggleWindowSize_Click(object sender, RoutedEventArgs e)
    {
        WindowState = WindowState == WindowState.Maximized
            ? WindowState.Normal
            : WindowState.Maximized;
    }

    private void OpenHardware_Click(object sender, RoutedEventArgs e)
    {
        if (_viewModel is { Rows: > 9 } or { Columns: > 9 })
        {
            MessageBox.Show(this,"Для аппаратной схемы выберите размер до 9 × 9.");
            return;
        }
        if (_viewModel is not null)
            new HardwareWindow(_viewModel.MatrixModel.ToMatrix()) { Owner = this }.Show();
    }

    private void OpenFunctions_Click(object sender, RoutedEventArgs e)
    {
        var window = new FunctionsWindow { Owner = this };
        window.ShowDialog();
    }

    private void AttachViewModel()
    {
        if (_viewModel is not null)
        {
            _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        }

        _viewModel = DataContext as MainViewModel;
        if (_viewModel is not null)
        {
            _viewModel.PropertyChanged += OnViewModelPropertyChanged;
        }

        UpdateCellSize();
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(MainViewModel.Rows) or nameof(MainViewModel.Columns) or nameof(MainViewModel.IsDemoActive))
        {
            UpdateCellSize();
        }
    }

    /// <summary>Fits small matrices to the panel; large ones keep the minimum cell and scroll.</summary>
    private void UpdateCellSize()
    {
        if (_viewModel is null || MatrixHost is null || MatrixView is null)
        {
            return;
        }

        // Host dimensions do not change when scrollbars appear, unlike ViewportWidth.
        double viewportWidth = MatrixHost.ActualWidth - MatrixHost.BorderThickness.Left - MatrixHost.BorderThickness.Right - 4;
        double viewportHeight = MatrixHost.ActualHeight - MatrixHost.BorderThickness.Top - MatrixHost.BorderThickness.Bottom - 4;
        if (viewportWidth < 2 || viewportHeight < 2)
        {
            return;
        }

        double extra = _viewModel.IsDemoActive ? 24 : 0;
                const double chromeWidth = 16 + 34 + 12 + 2;
        const double chromeHeight = 16 + 26 + 12 + 2;
        double byWidth = (viewportWidth - chromeWidth - extra) / _viewModel.Columns;
        double byHeight = (viewportHeight - chromeHeight - extra) / _viewModel.Rows;
        double zoom = MatrixZoom?.Value ?? 1.35;
        double size = Math.Clamp(Math.Floor(Math.Min(byWidth, byHeight) * Math.Min(zoom, 1.0)), 26, 120);
        if (Math.Abs(MatrixView.CellSize - size) >= 0.5)
            MatrixView.CellSize = size;
    }

    private void OnMatrixHostSizeChanged(object sender, SizeChangedEventArgs e) => UpdateCellSize();

    private void OnMatrixZoomChanged(object sender, RoutedPropertyChangedEventArgs<double> e) => UpdateCellSize();

    private void FitMatrix_Click(object sender, RoutedEventArgs e) => MatrixZoom.Value = 1;

    private void OnCellToggled(object? sender, CellToggleEventArgs e)
    {
        _viewModel?.ToggleCell(e.Row, e.Column);
    }
}


