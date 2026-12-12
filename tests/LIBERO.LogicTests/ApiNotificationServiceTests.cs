using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using LIBERO.Config;
using LIBERO.Contracts.Common;
using LIBERO.Contracts.Notifications;
using LIBERO.Models;
using LIBERO.Services.Api;
using LIBERO.Services.Auth;
using LIBERO.Services.Navigation;
using LIBERO.Services.Notifications;
using LIBERO.Services.Session;
using LIBERO.Services.Time;
using LIBERO.ViewModels.Auth;
using LIBERO.ViewModels.Pages;
using LIBERO.ViewModels.Shell;
using static LIBERO.LogicTests.T;
using ContractPagedNotifications = LIBERO.Contracts.Common.PagedResult<LIBERO.Contracts.Notifications.NotificationDto>;
using V = LIBERO.LogicTests.Phase7VmTests;

namespace LIBERO.LogicTests;

/// <summary>
/// BE-111 &amp; BE-110: kiểm thử adapter thông báo (<see cref="ApiNotificationService"/>), <see cref="NotificationDrawerViewModel"/>,
/// cờ <c>Api:UseNotifications</c>, và dịch vụ/VM giờ mở cửa (<see cref="ApiOpeningHoursService"/>, <see cref="OpeningHoursViewModel"/>).
/// </summary>
public static class ApiNotificationServiceTests
{
    private static readonly Uri Base = new("http://localhost:5080/");
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    public static void RunAll()
    {
        NotificationMappingAndErrors();
        NotificationDrawerViewModelFlow();
        NotificationFlagSelection();
        OpeningHoursServiceAndViewModel();
    }

    private sealed class StubHandler(Func<HttpRequestMessage, Task<HttpResponseMessage>> respond) : HttpMessageHandler
    {
        public List<HttpRequestMessage> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Requests.Add(request);
            return respond(request);
        }
    }

    private sealed class FakeTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }

    private sealed class FixedClock(DateTime now) : IClock
    {
        public DateTime Now { get; } = now;
    }

    private sealed class MutableSession : ISessionContext
    {
        public UserRole CurrentRole { get; private set; } = UserRole.Reader;
        public bool IsSignedIn { get; private set; }
        public string UserId { get; private set; } = string.Empty;
        public string DisplayName { get; private set; } = string.Empty;
        public string Initials => "LA";
        public string RoleDisplayName => CurrentRole.ToString();
        public event EventHandler? SessionChanged;

        public void SignIn(AuthenticatedUser user)
        {
            CurrentRole = user.Role;
            UserId = user.Id;
            DisplayName = user.FullName;
            IsSignedIn = true;
            SessionChanged?.Invoke(this, EventArgs.Empty);
        }

        public void SignOut()
        {
            IsSignedIn = false;
            UserId = string.Empty;
            DisplayName = string.Empty;
            CurrentRole = UserRole.Reader;
            SessionChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private sealed class TrackingNav : INavigationService
    {
        public AppRoute CurrentRoute { get; private set; }
        public object? CurrentParameter => LastParameter;
        public PageViewModelBase? CurrentPage => null;
        public AppRoute? LastRoute { get; private set; }
        public object? LastParameter { get; private set; }
        public bool CanGoBack => false;
        public Func<double>? ScrollOffsetProvider { get; set; }
        public event EventHandler<NavigatedEventArgs>? Navigated { add { } remove { } }
        public void Navigate(AppRoute route, object? parameter = null)
        {
            CurrentRoute = route;
            LastRoute = route;
            LastParameter = parameter;
        }
        public void NavigateRoot(AppRoute route, object? parameter = null) => Navigate(route, parameter);
        public void GoBack() { }
    }

    private static (ApiNotificationService Service, StubHandler Stub, InMemoryTokenStore Tokens) NewNotificationService(
        Func<HttpRequestMessage, Task<HttpResponseMessage>> respond,
        DateTime? today = null)
    {
        var stub = new StubHandler(respond);
        var tokens = new InMemoryTokenStore();
        tokens.Set("jwt-user");
        var client = ApiClientFactory.Create(new ApiOptions { BaseUrl = Base.ToString() }, tokens, null, stub);
        return (new ApiNotificationService(client, new FixedClock(today ?? new DateTime(2026, 12, 12, 10, 0, 0))), stub, tokens);
    }

    private static HttpResponseMessage JsonResponse(HttpStatusCode status, object payload) => new(status)
    {
        Content = new StringContent(JsonSerializer.Serialize(payload, Web), Encoding.UTF8, "application/json")
    };

    private static void NotificationMappingAndErrors()
    {
        Group("BE-111 · ApiNotificationService ánh xạ DTO, TargetScreen/Tab và xử lý lỗi");

        var today = new DateTime(2026, 12, 12, 10, 0, 0);
        var nowOffset = new DateTimeOffset(2026, 12, 12, 8, 30, 0, DateTimeOffset.Now.Offset);
        var dto = new NotificationListDto
        {
            UnreadCount = 2,
            Notifications = new ContractPagedNotifications
            {
                Page = 1,
                PageSize = 100,
                TotalCount = 4,
                Items =
                [
                    new NotificationDto
                    {
                        NotificationId = 11,
                        Type = NotificationType.Error,
                        Title = "Quá hạn",
                        Message = "Quá hạn 3 ngày",
                        TargetScreen = NotificationTargets.Loans,
                        TargetTab = NotificationTargets.LoansFines,
                        TargetRefId = "TX-2401",
                        IsRead = false,
                        CreatedAt = nowOffset
                    },
                    new NotificationDto
                    {
                        NotificationId = 12,
                        Type = NotificationType.Warning,
                        Title = "Đơn mới",
                        Message = "Chờ xác nhận",
                        TargetScreen = NotificationTargets.Desk,
                        TargetTab = NotificationTargets.DeskReservations,
                        IsRead = false,
                        CreatedAt = nowOffset.AddDays(-1)
                    },
                    new NotificationDto
                    {
                        NotificationId = 13,
                        Type = NotificationType.Info,
                        Title = "Sách mới",
                        Message = "Có bản mới",
                        TargetScreen = NotificationTargets.BookDetail,
                        TargetRefId = "42",
                        IsRead = true,
                        CreatedAt = nowOffset.AddDays(-3)
                    },
                    new NotificationDto
                    {
                        NotificationId = 14,
                        Type = NotificationType.Success,
                        Title = "Hệ thống",
                        Message = "Chỉ đọc",
                        TargetScreen = null,
                        IsRead = true,
                        CreatedAt = nowOffset.AddDays(-10)
                    }
                ]
            }
        };

        var (svc, stub, _) = NewNotificationService(req =>
        {
            if (req.Method == HttpMethod.Get && req.RequestUri!.AbsolutePath == "/api/notifications")
                return Task.FromResult(JsonResponse(HttpStatusCode.OK, dto));
            if (req.Method == HttpMethod.Put && req.RequestUri!.AbsolutePath == "/api/notifications/11/read")
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
            if (req.Method == HttpMethod.Put && req.RequestUri!.AbsolutePath == "/api/notifications/read-all")
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
            return Task.FromResult(JsonResponse(HttpStatusCode.NotFound, new ApiError { Status = 404, Message = "Không tìm thấy thông báo." }));
        }, today);

        var feedRes = Await(svc.GetNotificationsAsync(UserRole.Reader, unreadOnly: true));
        Check(feedRes.Success && feedRes.Value is not null, "GetNotificationsAsync thành công");
        Eq("/api/notifications?unreadOnly=true&page=1&pageSize=100", stub.Requests[0].RequestUri!.PathAndQuery, "gửi đúng query unreadOnly=true");
        Eq(4, feedRes.Value!.TotalCount, "giữ TotalCount");
        Eq(2, feedRes.Value.UnreadCount, "giữ UnreadCount");

        var items = feedRes.Value.Items;
        Eq("11", items[0].Id, "ánh xạ NotificationId");
        Eq(NotificationKind.Danger, items[0].Kind, "Error → NotificationKind.Danger");
        Eq("Hôm nay", items[0].RelativeTime, "ngày hôm nay → Hôm nay");
        Eq(AppRoute.MyLoans, items[0].TargetRoute, "TargetScreen 'loans' → AppRoute.MyLoans");
        Eq(2, items[0].TargetParameter, "TargetTab 'fines' → tab 2");

        Eq(NotificationKind.Warning, items[1].Kind, "Warning → NotificationKind.Warning");
        Eq("Hôm qua", items[1].RelativeTime, "hôm qua → Hôm qua");
        Eq(AppRoute.Desk, items[1].TargetRoute, "TargetScreen 'desk' → AppRoute.Desk");
        Eq(2, items[1].TargetParameter, "TargetTab 'reservations' → tab 2");

        Eq(AppRoute.BookDetail, items[2].TargetRoute, "TargetScreen 'detail' → AppRoute.BookDetail");
        Eq("42", items[2].TargetParameter, "TargetRefId '42' → param '42'");
        Eq("3 ngày trước", items[2].RelativeTime, "3 ngày trước");
        Check(items[3].TargetRoute is null, "TargetScreen null → không điều hướng");

        Check(Await(svc.MarkAsReadAsync("11")).Success, "MarkAsReadAsync thành công");
        Eq("/api/notifications/11/read", stub.Requests[^1].RequestUri!.AbsolutePath, "gọi đúng PUT /api/notifications/11/read");

        Check(!Await(svc.MarkAsReadAsync("abc")).Success, "id không hợp lệ → Fail, không gọi API");
        Check(Await(svc.MarkAllAsReadAsync()).Success, "MarkAllAsReadAsync thành công");
        Eq("/api/notifications/read-all", stub.Requests[^1].RequestUri!.AbsolutePath, "gọi đúng PUT /api/notifications/read-all");

        var (s404, _, _) = NewNotificationService(_ => Task.FromResult(JsonResponse(HttpStatusCode.NotFound, new ApiError { Status = 404, Message = "Không tìm thấy thông báo." })));
        Check(!Await(s404.MarkAsReadAsync("999")).Success, "404 → Fail");

        var (s500, _, _) = NewNotificationService(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.InternalServerError)));
        Eq(ApiFailure.ServerMessage, Await(s500.GetNotificationsAsync(UserRole.Reader)).Message, "500 → ServerMessage");

        var (sNet, _, _) = NewNotificationService(_ => throw new HttpRequestException("offline"));
        Eq(ApiFailure.NetworkMessage, Await(sNet.GetNotificationsAsync(UserRole.Reader)).Message, "mất mạng → NetworkMessage");
    }

    private static void NotificationDrawerViewModelFlow()
    {
        Group("BE-111 · NotificationDrawerViewModel: không gọi khi chưa đăng nhập, tải/lọc/đọc & báo lỗi");

        var shouldFail = false;
        var markAllCalled = 0;
        var markedIds = new List<string>();
        var list = new List<NotificationDto>
        {
            new()
            {
                NotificationId = 1, Type = NotificationType.Error, Title = "Nợ phạt", Message = "15.000 đ",
                TargetScreen = NotificationTargets.Loans, TargetTab = NotificationTargets.LoansFines,
                IsRead = false, CreatedAt = DateTimeOffset.UtcNow
            },
            new()
            {
                NotificationId = 2, Type = NotificationType.Info, Title = "Đã xem", Message = "Thông báo cũ",
                IsRead = true, CreatedAt = DateTimeOffset.UtcNow.AddDays(-1)
            }
        };

        var (svc, stub, _) = NewNotificationService(req =>
        {
            if (shouldFail)
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.InternalServerError));

            if (req.Method == HttpMethod.Get && req.RequestUri!.AbsolutePath == "/api/notifications")
            {
                var unreadOnly = req.RequestUri.Query.Contains("unreadOnly=true", StringComparison.Ordinal);
                var filtered = unreadOnly ? list.Where(x => !x.IsRead).ToList() : list.ToList();
                return Task.FromResult(JsonResponse(HttpStatusCode.OK, new NotificationListDto
                {
                    UnreadCount = list.Count(x => !x.IsRead),
                    Notifications = new ContractPagedNotifications
                    {
                        Items = filtered, Page = 1, PageSize = 100, TotalCount = filtered.Count
                    }
                }));
            }

            if (req.Method == HttpMethod.Put && req.RequestUri!.AbsolutePath == "/api/notifications/1/read")
            {
                markedIds.Add("1");
                list[0] = new NotificationDto
                {
                    NotificationId = 1, Type = NotificationType.Error, Title = "Nợ phạt", Message = "15.000 đ",
                    TargetScreen = NotificationTargets.Loans, TargetTab = NotificationTargets.LoansFines,
                    IsRead = true, CreatedAt = list[0].CreatedAt
                };
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
            }

            if (req.Method == HttpMethod.Put && req.RequestUri!.AbsolutePath == "/api/notifications/read-all")
            {
                markAllCalled++;
                for (var i = 0; i < list.Count; i++)
                {
                    var x = list[i];
                    list[i] = new NotificationDto
                    {
                        NotificationId = x.NotificationId, Type = x.Type, Title = x.Title, Message = x.Message,
                        TargetScreen = x.TargetScreen, TargetTab = x.TargetTab, TargetRefId = x.TargetRefId,
                        IsRead = true, CreatedAt = x.CreatedAt
                    };
                }
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
            }

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
        });

        var session = new MutableSession();
        var nav = new TrackingNav();
        var toasts = new V.FakeToasts();
        var vm = new NotificationDrawerViewModel(session, svc, nav, toasts);

        Thread.Sleep(50);
        Eq(0, stub.Requests.Count, "chưa đăng nhập thì KHÔNG gọi GET /api/notifications");
        Eq(0, vm.TotalCount, "chưa đăng nhập: TotalCount = 0");

        session.SignIn(new AuthenticatedUser("22520001", "Lê Minh Anh", "anh@uit.edu.vn", UserRole.Reader));
        Check(V.WaitFor(() => !vm.IsLoading && vm.TotalCount == 2), "sau khi đăng nhập tự tải thông báo");
        Eq(1, vm.UnreadCount, "UnreadCount = 1");
        Check(vm.HasCriticalUnread, "có thông báo Error chưa đọc → HasCriticalUnread = true");

        // Lọc Chưa đọc: vẫn giữ TotalCount=2 và UnreadCount=1.
        vm.ShowUnreadCommand.Execute(null);
        Check(V.WaitFor(() => vm.ShowUnreadOnly && !vm.IsLoading && vm.VisibleItems.Count == 1), "lọc Chưa đọc chỉ hiện 1 dòng");
        Eq(2, vm.TotalCount, "lọc Chưa đọc vẫn giữ TotalCount = 2");

        // Bấm mở thông báo → gọi PUT /1/read, giảm UnreadCount về 0, đóng drawer và điều hướng đúng tab.
        vm.Open();
        Check(V.WaitFor(() => !vm.IsLoading), "mở drawer tải lại dữ liệu");
        vm.VisibleItems[0].OpenCommand.Execute(null);
        Check(V.WaitFor(() => markedIds.Count == 1 && nav.LastRoute == AppRoute.MyLoans), "mở thông báo → đánh dấu đã đọc và điều hướng");
        Eq(2, nav.LastParameter, "điều hướng tới đúng tab Tiền phạt (2)");
        Eq(0, vm.UnreadCount, "UnreadCount giảm về 0");
        Check(!vm.IsOpen, "đóng drawer sau khi mở thông báo");

        // Khôi phục lại 1 thông báo chưa đọc để test MarkAllRead
        list[0] = new NotificationDto
        {
            NotificationId = 1, Type = NotificationType.Warning, Title = "Nhắc hạn", Message = "Còn 1 ngày",
            IsRead = false, CreatedAt = DateTimeOffset.UtcNow
        };
        vm.ShowAllCommand.Execute(null);
        Check(V.WaitFor(() => !vm.IsLoading && vm.UnreadCount == 1), "nạp lại 1 thông báo chưa đọc");
        vm.MarkAllReadCommand.Execute(null);
        Check(V.WaitFor(() => markAllCalled == 1 && vm.UnreadCount == 0), "Đọc tất cả gọi PUT /read-all và đặt UnreadCount = 0");

        // Lỗi server → HasError = true, KHÔNG hiện trạng thái rỗng giả.
        shouldFail = true;
        vm.RetryCommand.Execute(null);
        Check(V.WaitFor(() => !vm.IsLoading && vm.HasError), "API lỗi → hiện HasError");
        Check(!vm.IsEmpty, "lỗi tải không hiện màn hình rỗng 'Bạn đã xem hết thông báo'");

        // Đăng xuất → xóa sạch danh sách, không gọi API.
        var reqCountBeforeSignOut = stub.Requests.Count;
        session.SignOut();
        Thread.Sleep(50);
        Eq(reqCountBeforeSignOut, stub.Requests.Count, "đăng xuất không gọi API");
        Eq(0, vm.VisibleItems.Count, "đăng xuất xóa danh sách hiển thị");
    }

    private static void NotificationFlagSelection()
    {
        Group("BE-111 · Cờ Api:UseNotifications bật/tắt được");

        var off = ApiOptions.Load(null);
        var on = ApiOptions.Load(null, n => n == "Api__UseNotifications" ? "true" : null);

        var (apiSvc, _, _) = NewNotificationService(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)));
        var pickedOff = ServiceSelector.Pick<INotificationService>("Notifications", off.UseNotifications, () => new MockNotificationService(), () => apiSvc);
        var pickedOn = ServiceSelector.Pick<INotificationService>("Notifications", on.UseNotifications, () => new MockNotificationService(), () => apiSvc);

        Check(pickedOff is MockNotificationService, "tắt UseNotifications → MockNotificationService");
        Check(pickedOn is ApiNotificationService && on.AnyEnabled, "bật UseNotifications → ApiNotificationService");
    }

    private static void OpeningHoursServiceAndViewModel()
    {
        Group("BE-110 · ApiOpeningHoursService & OpeningHoursViewModel");

        var failHours = false;
        var stub = new StubHandler(req =>
        {
            if (failHours)
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.InternalServerError));

            if (req.RequestUri!.AbsolutePath == "/api/public/opening-hours")
            {
                return Task.FromResult(JsonResponse(HttpStatusCode.OK, new LibraryHoursDto
                {
                    OpenTime = new TimeOnly(8, 0),
                    CloseTime = new TimeOnly(21, 0),
                    OpenIsoWeekdays = [1, 2, 3, 4, 5]
                }));
            }

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
        });
        var client = ApiClientFactory.Create(new ApiOptions { BaseUrl = Base.ToString() }, new InMemoryTokenStore(), null, stub);
        var svc = new ApiOpeningHoursService(client);

        // Thứ 2 10:00 → đang mở (08:00–21:00, T2–T6)
        var monday10am = new FakeTimeProvider(new DateTimeOffset(2026, 12, 14, 10, 0, 0, TimeSpan.Zero));
        var vm = new OpeningHoursViewModel(monday10am, svc);
        Check(V.WaitFor(() => vm.OpenTime == "08:00"), "OpeningHoursViewModel cập nhật giờ mở cửa từ API");
        Eq("21:00", vm.CloseTime, "cập nhật giờ đóng cửa");
        Check(vm.DaysText.Contains("Thứ 2 – Thứ 6"), "cập nhật DaysText theo OpenIsoWeekdays");
        Check(vm.IsOpenNow, "Thứ 2 lúc 10:00 → Đang mở cửa");

        // Thứ 7 10:00 với lịch T2–T6 → Đang đóng cửa
        var saturday10am = new FakeTimeProvider(new DateTimeOffset(2026, 12, 12, 10, 0, 0, TimeSpan.Zero));
        var vmSat = new OpeningHoursViewModel(saturday10am, svc);
        Check(V.WaitFor(() => vmSat.OpenTime == "08:00"), "nạp lịch T2–T6");
        Check(!vmSat.IsOpenNow, "Thứ 7 nghỉ khi lịch là T2–T6");

        // DTO sai (CloseTime <= OpenTime) → Fail
        var badStub = new StubHandler(_ => Task.FromResult(JsonResponse(HttpStatusCode.OK, new LibraryHoursDto
        {
            OpenTime = new TimeOnly(20, 0),
            CloseTime = new TimeOnly(7, 0),
            OpenIsoWeekdays = [1, 2]
        })));
        var badSvc = new ApiOpeningHoursService(ApiClientFactory.Create(new ApiOptions { BaseUrl = Base.ToString() }, new InMemoryTokenStore(), null, badStub));
        Check(!Await(badSvc.GetOpeningHoursAsync()).Success, "CloseTime <= OpenTime → Fail");

        // Lỗi mạng/500 → giữ mặc định BR-37 (07:30–20:00)
        failHours = true;
        var fallbackVm = new OpeningHoursViewModel(monday10am, svc);
        Thread.Sleep(50);
        Eq("07:30", fallbackVm.OpenTime, "API lỗi → giữ mặc định 07:30");
        Eq("20:00", fallbackVm.CloseTime, "API lỗi → giữ mặc định 20:00");
        Check(fallbackVm.IsOpenNow, "Thứ 2 10:00 trong giờ mặc định → Đang mở cửa");
    }
}
