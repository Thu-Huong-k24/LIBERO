using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using LIBERO.ViewModels.Base;

namespace LIBERO.Controls;

/// <summary>Một nút trên thanh phân trang. Number = 0 là dấu "…" (không bấm được).</summary>
public sealed class PageButtonItem
{
    public PageButtonItem(int number, bool isCurrent)
    {
        Number = number;
        IsCurrent = isCurrent;
    }

    public int Number { get; }

    public bool IsCurrent { get; }

    public bool IsEllipsis => Number == 0;

    public string Text => IsEllipsis ? "…" : Number.ToString();
}

/// <summary>
/// Thanh phân trang: dòng "Hiển thị a–b / tổng", nút trang trước/sau, các số trang (có "…" khi nhiều trang)
/// và ô chọn số mục mỗi trang. CurrentPage và PageSize liên kết hai chiều với ViewModel;
/// đổi PageSize thì tự về trang 1. Không có dữ liệu (TotalItems = 0) thì ẩn.
/// Dùng: &lt;controls:Pager CurrentPage="{Binding Page}" PageSize="{Binding PageSize}" TotalItems="{Binding Total}" /&gt;.
/// Giao diện: Resources/Styles/DataControls.xaml.
/// </summary>
public class Pager : Control
{
    private static readonly IReadOnlyList<int> DefaultPageSizes = new[] { 4, 8, 24 };

    public static readonly DependencyProperty CurrentPageProperty = DependencyProperty.Register(
        nameof(CurrentPage), typeof(int), typeof(Pager),
        new FrameworkPropertyMetadata(1, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnPagingChanged, CoerceCurrentPage));

    public static readonly DependencyProperty PageSizeProperty = DependencyProperty.Register(
        nameof(PageSize), typeof(int), typeof(Pager),
        new FrameworkPropertyMetadata(8, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnPageSizeChanged));

    public static readonly DependencyProperty TotalItemsProperty = DependencyProperty.Register(
        nameof(TotalItems), typeof(int), typeof(Pager), new PropertyMetadata(0, OnTotalItemsChanged));

    public static readonly DependencyProperty PageSizeOptionsProperty = DependencyProperty.Register(
        nameof(PageSizeOptions), typeof(IEnumerable<int>), typeof(Pager), new PropertyMetadata(DefaultPageSizes));

    public static readonly DependencyProperty ShowPageSizeProperty = DependencyProperty.Register(
        nameof(ShowPageSize), typeof(bool), typeof(Pager), new PropertyMetadata(true));

    private static readonly DependencyPropertyKey PageCountPropertyKey = DependencyProperty.RegisterReadOnly(
        nameof(PageCount), typeof(int), typeof(Pager), new PropertyMetadata(1));

    private static readonly DependencyPropertyKey SummaryTextPropertyKey = DependencyProperty.RegisterReadOnly(
        nameof(SummaryText), typeof(string), typeof(Pager), new PropertyMetadata(string.Empty));

    private static readonly DependencyPropertyKey PagesPropertyKey = DependencyProperty.RegisterReadOnly(
        nameof(Pages), typeof(IReadOnlyList<PageButtonItem>), typeof(Pager), new PropertyMetadata(Array.Empty<PageButtonItem>()));

    private static readonly DependencyPropertyKey HasItemsPropertyKey = DependencyProperty.RegisterReadOnly(
        nameof(HasItems), typeof(bool), typeof(Pager), new PropertyMetadata(false));

    public static readonly DependencyProperty PageCountProperty = PageCountPropertyKey.DependencyProperty;
    public static readonly DependencyProperty SummaryTextProperty = SummaryTextPropertyKey.DependencyProperty;
    public static readonly DependencyProperty PagesProperty = PagesPropertyKey.DependencyProperty;
    public static readonly DependencyProperty HasItemsProperty = HasItemsPropertyKey.DependencyProperty;

    static Pager()
    {
        DefaultStyleKeyProperty.OverrideMetadata(typeof(Pager), new FrameworkPropertyMetadata(typeof(Pager)));
    }

    public Pager()
    {
        PreviousCommand = new RelayCommand(_ => CurrentPage -= 1, _ => CurrentPage > 1);
        NextCommand = new RelayCommand(_ => CurrentPage += 1, _ => CurrentPage < PageCount);
        GoToCommand = new RelayCommand(
            parameter =>
            {
                if (parameter is int page)
                {
                    CurrentPage = page;
                }
            },
            parameter => parameter is int page && page >= 1 && page <= PageCount);
        Recompute();
    }

    /// <summary>Trang hiện tại (bắt đầu từ 1); tự giới hạn trong 1..PageCount.</summary>
    public int CurrentPage
    {
        get => (int)GetValue(CurrentPageProperty);
        set => SetValue(CurrentPageProperty, value);
    }

    /// <summary>Số mục mỗi trang.</summary>
    public int PageSize
    {
        get => (int)GetValue(PageSizeProperty);
        set => SetValue(PageSizeProperty, value);
    }

    /// <summary>Tổng số mục (của toàn bộ kết quả, không phải của trang).</summary>
    public int TotalItems
    {
        get => (int)GetValue(TotalItemsProperty);
        set => SetValue(TotalItemsProperty, value);
    }

    public IEnumerable<int> PageSizeOptions
    {
        get => (IEnumerable<int>)GetValue(PageSizeOptionsProperty);
        set => SetValue(PageSizeOptionsProperty, value);
    }

    public bool ShowPageSize
    {
        get => (bool)GetValue(ShowPageSizeProperty);
        set => SetValue(ShowPageSizeProperty, value);
    }

    public int PageCount => (int)GetValue(PageCountProperty);

    public string SummaryText => (string)GetValue(SummaryTextProperty);

    public IReadOnlyList<PageButtonItem> Pages => (IReadOnlyList<PageButtonItem>)GetValue(PagesProperty);

    public bool HasItems => (bool)GetValue(HasItemsProperty);

    public ICommand PreviousCommand { get; }

    public ICommand NextCommand { get; }

    /// <summary>Tham số: số trang (int).</summary>
    public ICommand GoToCommand { get; }

    /// <summary>
    /// Tính danh sách nút trang: luôn có trang đầu, trang cuối, trang hiện tại và hai trang kề; chèn "…" ở chỗ hở.
    /// Tối đa 7 trang thì hiện đủ.
    /// </summary>
    public static IReadOnlyList<PageButtonItem> BuildPages(int current, int pageCount)
    {
        if (pageCount <= 0)
        {
            return Array.Empty<PageButtonItem>();
        }

        var numbers = new SortedSet<int>();
        if (pageCount <= 7)
        {
            for (var i = 1; i <= pageCount; i++)
            {
                numbers.Add(i);
            }
        }
        else
        {
            numbers.Add(1);
            numbers.Add(pageCount);
            for (var i = current - 1; i <= current + 1; i++)
            {
                if (i >= 1 && i <= pageCount)
                {
                    numbers.Add(i);
                }
            }

            if (current <= 2)
            {
                numbers.Add(3);
            }

            if (current >= pageCount - 1)
            {
                numbers.Add(pageCount - 2);
            }
        }

        var items = new List<PageButtonItem>();
        var previous = 0;
        foreach (var number in numbers)
        {
            if (previous != 0 && number - previous > 1)
            {
                items.Add(new PageButtonItem(0, false));
            }

            items.Add(new PageButtonItem(number, number == current));
            previous = number;
        }

        return items;
    }

    private int ComputePageCount()
    {
        var size = Math.Max(1, PageSize);
        return Math.Max(1, (int)Math.Ceiling(TotalItems / (double)size));
    }

    private void Recompute()
    {
        var pageCount = ComputePageCount();
        var page = Math.Clamp(CurrentPage, 1, pageCount);
        var total = TotalItems;

        SetValue(PageCountPropertyKey, pageCount);
        SetValue(HasItemsPropertyKey, total > 0);

        if (total == 0)
        {
            SetValue(SummaryTextPropertyKey, "Không có mục nào");
        }
        else
        {
            var first = (page - 1) * PageSize + 1;
            var last = Math.Min(page * PageSize, total);
            SetValue(SummaryTextPropertyKey, $"Hiển thị {first}–{last} / {total}");
        }

        SetValue(PagesPropertyKey, BuildPages(page, pageCount));
        CommandManager.InvalidateRequerySuggested();
    }

    private static object CoerceCurrentPage(DependencyObject d, object value)
    {
        var pager = (Pager)d;
        return Math.Clamp((int)value, 1, pager.ComputePageCount());
    }

    private static void OnPagingChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        ((Pager)d).Recompute();
    }

    private static void OnPageSizeChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var pager = (Pager)d;
        pager.SetCurrentValue(CurrentPageProperty, 1);
        pager.CoerceValue(CurrentPageProperty);
        pager.Recompute();
    }

    private static void OnTotalItemsChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var pager = (Pager)d;
        pager.CoerceValue(CurrentPageProperty);
        pager.Recompute();
    }
}
