using System.Windows.Input;
using LIBERO.ViewModels.Base;

namespace LIBERO.ViewModels.Pages;

/// <summary>Một nút "đi tới màn hình khác" trên trang placeholder.</summary>
public sealed class RouteLinkViewModel : ViewModelBase
{
    public RouteLinkViewModel(string title, ICommand command)
    {
        Title = title;
        Command = command;
    }

    public string Title { get; }

    public ICommand Command { get; }
}
