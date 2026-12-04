# LIBERO Logic Harness

Chạy được trên Windows/Linux/macOS với .NET 8 SDK, **không cần** WPF hay gói NuGet nào (chỉ tham chiếu dự án `LIBERO.Contracts`, thư viện DTO chỉ dùng BCL).

Biên dịch riêng tầng Models, Data, Services/Data, Services/Api (`ApiClient`, ánh xạ lỗi, `ApiOptions`), các ViewModel và các lớp dịch vụ không phụ thuộc WPF cùng bộ kiểm thử
`../LIBERO.LogicTests` (do `TestKit.cs` tự viết, không dùng xUnit/NUnit).

```
dotnet run --project tests/LogicHarness
```

- `Stubs.cs` chỉ thay thế hai kiểu của WPF (`BadgeKind`/`TrendDirection` và `CommandManager`) để ViewModel biên dịch ngoài WPF.
- Bộ này **không** kiểm tra XAML, bố cục, màu sắc hay hành vi thật của cửa sổ; xem `tools/xaml_check.py` và `docs/FINAL_FRONTEND_QA_REPORT.md`.
- Thoát với mã 1 nếu có kiểm tra thất bại.
