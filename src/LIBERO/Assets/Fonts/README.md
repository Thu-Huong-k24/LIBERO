# Font Lora (tùy chọn)

Prototype dùng **Lora** cho tiêu đề. Hiện tại ứng dụng dùng **Georgia** làm dự phòng nên build được ngay.

## Cách chuyển sang Lora
1. Tải Lora từ Google Fonts (giấy phép OFL). Dùng **bản static `.ttf`**, không dùng file variable font (WPF hỗ trợ variable font không tốt).
2. Chép vào thư mục này (`src/LIBERO/Assets/Fonts/`) các file:
   - `Lora-Medium.ttf`, `Lora-SemiBold.ttf`, `Lora-Bold.ttf`, `Lora-MediumItalic.ttf`
3. `LIBERO.csproj` đã khai báo sẵn `Assets\Fonts\**\*.ttf` là `Resource`, không cần sửa.
4. Mở `Resources/Typography.xaml`, thay đúng một dòng:

   ```xml
   <FontFamily x:Key="HeadingFontFamily">/LIBERO;component/Assets/Fonts/#Lora, Georgia</FontFamily>
   ```
5. Build lại. Mọi style tiêu đề tự dùng Lora; nếu thiếu file, WPF quay về Georgia.

Không cần sửa style nào khác.
