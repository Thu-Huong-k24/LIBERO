# LIBERO - Giai đoạn 1: Nền tảng WPF (hướng dẫn build trên Windows)

Phạm vi: project WPF .NET 8, theme sáng/tối, resource/style nền tảng, `ViewModelBase`, `RelayCommand`,
cửa sổ thử nghiệm giao diện. **Chưa có** màn hình nghiệp vụ, backend, database.

> Mã trong gói này chưa được build hay chạy thử trên Windows. Bạn là người build đầu tiên;
> nếu có lỗi, gửi lại nguyên văn thông báo lỗi để sửa.

## 1. Chép file vào workspace
Giải nén gói, rồi chép nội dung vào thư mục gốc `LIBERO_Workspace` (giữ nguyên cấu trúc thư mục).

**Ghi đè 3 file có sẵn** (hãy sao lưu trước nếu bạn đã sửa):
- `src/LIBERO/LIBERO.csproj`
- `src/LIBERO/App.xaml`
- `src/LIBERO/App.xaml.cs`

**Không đụng tới:** `MainWindow.xaml(.cs)`, `Properties/AssemblyInfo.cs` (nếu có), `LIBERO.sln`.
Tất cả file còn lại là file mới.

## 2. Package NuGet
| Package | Phiên bản | Mục đích Giai đoạn 1 |
|---|---|---|
| `MaterialDesignThemes` | 5.1.0 | `md:Card`, theme nền MaterialDesign (`BundledTheme`, `PaletteHelper`); `DialogHost`/`PopupBox` dùng ở các giai đoạn sau |

Không thêm package nào khác. Cần internet ở lần Restore đầu.

## 3. Build và chạy
1. Mở `LIBERO.sln` bằng Visual Studio 2022 (có workload ".NET desktop development", .NET 8 SDK).
2. `Build > Rebuild Solution` (cấu hình Debug).
3. Nhấn F5. Cửa sổ "LIBERO - Kiểm tra giao diện (Giai đoạn 1)" mở ra theo chế độ sáng/tối của Windows.

## 4. Danh sách kiểm tra bằng mắt
- [ ] Nút "Đổi sáng / tối" chuyển toàn bộ màu; ô màu ở mục 1 đổi theo.
- [ ] Nút: Primary/Gold/Danger có gradient; Outline có **nền kem đặc**; rê chuột nút nổi lên, bấm thì thu nhỏ nhẹ; nút Disabled mờ.
- [ ] Nút quay lại (mũi tên): rê chuột thì đổi nền và dịch trái 2px.
- [ ] Ô nhập: hint hiện khi trống; rê chuột / focus thì viền chuyển xanh olive; ComboBox mở danh sách bo góc.
- [ ] Bảng: tiêu đề nền đậm chữ kem, gạch chân vàng, mọi cột căn giữa, badge đúng màu.
- [ ] Mục 7: đủ 43 icon (không ô trống). Mục 8: đủ 10 ảnh.
- [ ] Chữ tiêu đề dùng Georgia (chưa có Lora).

## 5. Cấu hình font Lora (sau này)
Xem `src/LIBERO/Assets/Fonts/README.md`. Chỉ phải đổi **một dòng** `HeadingFontFamily` trong `Resources/Typography.xaml`.

## 6. Tài nguyên được sinh từ prototype
Script: `tools/extract_prototype_assets.py` (Python 3.9+, `pip install pillow`).

```
python tools/extract_prototype_assets.py --html LIBERO___Web_Prototype.html --out src/LIBERO --images --icons
```

| Ảnh nguồn (HTML) | File PNG đầu ra (trong `src/LIBERO/`) |
|---|---|
| `--i-m2` | `Assets/Images/Mascot/mascot-reading.png` |
| `--i-happy` | `Assets/Images/Mascot/mascot-happy.png` |
| `--i-focus` | `Assets/Images/Mascot/mascot-focus.png` |
| `--i-wink` | `Assets/Images/Mascot/mascot-wink.png` |
| `--i-exp` | `Assets/Images/Mascot/mascot-explore.png` |
| `--i-bn` | `Assets/Images/Banners/slogan-banner.png` |
| `--i-bk` | `Assets/Images/Decor/icon-book.png` |
| `--i-st` | `Assets/Images/Decor/icon-books-stack.png` |
| `--i-ap` | `Assets/Images/Decor/icon-apple.png` |
| `--i-mg` | `Assets/Images/Decor/icon-magnifier.png` |

Các file PNG này **đã có sẵn** trong gói; chỉ chạy lại script khi muốn tạo lại.
`--icons` tạo lại `Resources/Icons.xaml`.

## 7. Lỗi thường gặp
| Triệu chứng | Cách xử lý |
|---|---|
| `Cannot locate resource 'assets/images/...png'` | Thiếu file PNG hoặc sai đường dẫn; kiểm tra thư mục `Assets/Images/` |
| Lỗi restore `MaterialDesignThemes` | Kiểm tra mạng / nguồn NuGet |
| Lỗi biên dịch ở `ThemeService.cs` dòng `SetBaseTheme(...)` | Gửi lại lỗi để đổi cách gọi API MaterialDesign |
| Cửa sổ mở nhưng không đổi theme | Gửi lại thông báo trong cửa sổ Output |
| Ô icon trống | Khóa `Kind` không có trong `Resources/Icons.xaml` |

## 8. Hạn chế đã biết ở Giai đoạn 1
- Bảng: chưa có mũi tên sắp xếp, chưa kéo đổi cỡ cột; góc của bảng trong thẻ chưa được cắt bo tròn (làm ở Giai đoạn 4).
- PasswordBox chưa có nút mắt (Giai đoạn 3).
- Icon nền trang trí chưa có bản cho chế độ tối (Giai đoạn 2).
- Ngăn xếp điều hướng, hộp thoại, toast, công tắc sáng/tối dạng viên thuốc: Giai đoạn 2.
