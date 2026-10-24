using LIBERO.Models;
using LIBERO.ViewModels.Pages;

namespace LIBERO.Services.Navigation;

public interface IPageFactory
{
    PageViewModelBase Create(AppRoute route, object? parameter);
}

public sealed class NavigationService : INavigationService
{
    private sealed class Entry
    {
        public Entry(AppRoute route, object? parameter, PageViewModelBase page)
        {
            Route = route;
            Parameter = parameter;
            Page = page;
        }

        public AppRoute Route { get; }
        public object? Parameter { get; }
        public PageViewModelBase Page { get; }
        public double ScrollOffset { get; set; }
    }

    private readonly IPageFactory _pageFactory;
    private readonly Stack<Entry> _history = new();
    private Entry? _current;

    public NavigationService(IPageFactory pageFactory)
    {
        _pageFactory = pageFactory ?? throw new ArgumentNullException(nameof(pageFactory));
    }

    public AppRoute CurrentRoute => _current?.Route ?? AppRoute.Dashboard;

    public object? CurrentParameter => _current?.Parameter;

    public PageViewModelBase? CurrentPage => _current?.Page;

    public bool CanGoBack => _history.Count > 0;

    public Func<double>? ScrollOffsetProvider { get; set; }

    public event EventHandler<NavigatedEventArgs>? Navigated;

    public void NavigateRoot(AppRoute route, object? parameter = null)
    {
        _history.Clear();
        SetCurrent(CreateEntry(route, parameter), isBack: false, scrollOffset: 0);
    }

    public void Navigate(AppRoute route, object? parameter = null)
    {
        if (_current != null && _current.Route == route && Equals(_current.Parameter, parameter))
        {
            return;
        }

        if (_current != null)
        {
            _current.ScrollOffset = ScrollOffsetProvider?.Invoke() ?? 0;
            _history.Push(_current);
        }

        SetCurrent(CreateEntry(route, parameter), isBack: false, scrollOffset: 0);
    }

    public void GoBack()
    {
        if (_history.Count == 0)
        {
            return;
        }

        var previous = _history.Pop();
        SetCurrent(previous, isBack: true, scrollOffset: previous.ScrollOffset);
    }

    private Entry CreateEntry(AppRoute route, object? parameter)
        => new(route, parameter, _pageFactory.Create(route, parameter));

    private void SetCurrent(Entry entry, bool isBack, double scrollOffset)
    {
        _current = entry;
        Navigated?.Invoke(this, new NavigatedEventArgs(entry.Route, entry.Parameter, entry.Page, isBack, scrollOffset));
    }
}
