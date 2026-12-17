namespace LzsCover.App.Services;

using System.Windows;
using Microsoft.Win32;

/// <summary>Thin wrapper around the Win32 dialogs so view models stay UI-framework free.</summary>
public sealed class DialogService
{
    public string? OpenMatrixFile()
    {
        var dialog = new OpenFileDialog
        {
            Title = "Открыть матрицу",
            Filter = "Текстовая матрица (*.txt)|*.txt|Все файлы (*.*)|*.*",
            CheckFileExists = true,
        };

        return dialog.ShowDialog(Owner) == true ? dialog.FileName : null;
    }

    public string? SaveFile(string suggestedName, string filter)
    {
        var dialog = new SaveFileDialog
        {
            Title = "Сохранить",
            FileName = suggestedName,
            Filter = filter,
            AddExtension = true,
            OverwritePrompt = true,
        };

        return dialog.ShowDialog(Owner) == true ? dialog.FileName : null;
    }

    public string? GetClipboardText() =>
        Clipboard.ContainsText() ? Clipboard.GetText() : null;


    public void ShowMessage(string message, string title = "LzsCover")
    {
        MessageBox.Show(Owner, message, title, MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private static Window? Owner => Application.Current?.MainWindow;
}
