using System.IO;
using Microsoft.Win32;

namespace LIBERO.Services.Dialogs;

public sealed class FileDialogService : IFileDialogService
{
    private const long MaxImageBytes = 5 * 1024 * 1024;

    public string? PickImage(out string? error)
    {
        error = null;
        var dialog = new OpenFileDialog
        {
            Title = "Chọn ảnh bìa",
            Filter = "Ảnh bìa (*.jpg;*.jpeg;*.png)|*.jpg;*.jpeg;*.png",
            CheckFileExists = true
        };

        if (dialog.ShowDialog() != true)
        {
            return null;
        }

        if (new FileInfo(dialog.FileName).Length > MaxImageBytes)
        {
            error = "Ảnh quá lớn (tối đa 5 MB).";
            return null;
        }

        return dialog.FileName;
    }

    public string? PickSaveCsv(string suggestedFileName)
    {
        var dialog = new SaveFileDialog
        {
            Title = "Xuất dữ liệu kho sách",
            Filter = "CSV (*.csv)|*.csv",
            FileName = suggestedFileName,
            AddExtension = true,
            DefaultExt = ".csv"
        };

        return dialog.ShowDialog() == true ? dialog.FileName : null;
    }
}
