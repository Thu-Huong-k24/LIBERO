using System.IO;
using LIBERO.Contracts.Common;
using Microsoft.Win32;

namespace LIBERO.Services.Dialogs;

public sealed class FileDialogService : IFileDialogService
{
    public string? PickImage(out string? error)
    {
        error = null;
        var dialog = new OpenFileDialog
        {
            Title = "Chọn ảnh bìa",
            Filter = "Ảnh bìa (*.jpg;*.jpeg;*.png;*.webp)|*.jpg;*.jpeg;*.png;*.webp",
            CheckFileExists = true
        };

        if (dialog.ShowDialog() != true)
        {
            return null;
        }

        if (new FileInfo(dialog.FileName).Length > ValidationLimits.CoverImageMaxBytes)
        {
            error = "Ảnh vượt quá 5 MB.";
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
