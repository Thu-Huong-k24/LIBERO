<sub>[← Phụ lục B. Nhật ký quyết định hiệu chỉnh](phu-luc-b-nhat-ky-quyet-dinh-hieu-chinh.md) | [Phụ lục D. Câu hỏi mở cần nhóm xác nhận →](phu-luc-d-cau-hoi-mo-can-nhom-xac-nhan.md)</sub>

# Phụ lục C. Đặc tả màn hình giao diện

Đặc tả 23 màn hình lấy từ SDD chương 5. Hình prototype gốc nằm trong SDD.docx và không nhúng lại ở đây; cột trạng thái cho biết mức hoàn thành mã nguồn tại thời điểm viết SDD.

#### C.2.1 Sign In (Đăng nhập)

| Screen | SCR-01 – Sign In (Đăng nhập) |
| :-: | :-: |
| Actor / Vai trò | Guest → Reader / Librarian / Admin |
| Use case / FR | UC-01 / FR-AUTH-01…05, FR-AUTH-08 |
| Description | Cho phép người dùng đăng nhập bằng email hoặc mã người dùng cùng mật khẩu; điều hướng tới dashboard đúng vai trò. |
| Screen Access | Mở ứng dụng, hoặc bị chuyển về đây khi token hết hạn (401) hoặc khi người dùng bấm Đăng xuất. |

#### Elements

| Nhóm / Trường | Kiểu điều khiển | Ràng buộc | Mặc định / Ghi chú |
| :-: | :-: | :-: | :-: |
| Ô đăng nhập | TextBox | Bắt buộc; chấp nhận email hoặc UserCode | Placeholder "Email hoặc mã người dùng" |
| Mật khẩu | PasswordBox | Bắt buộc; ≥ 8 ký tự khi đặt lại | Nút mắt để hiện/ẩn mật khẩu (FR-AUTH-04) |
| Ghi nhớ đăng nhập | CheckBox | Tùy chọn | Chỉ nhớ UserCode, không nhớ mật khẩu |
| Nút Đăng nhập | Button (primary) | Disabled khi 2 ô trống | Enter = bấm nút |
| Quên mật khẩu | Hyperlink | – | Mở SCR-03 |
| Đăng ký | Hyperlink | – | Mở SCR-02 (chỉ Reader) |
| Trạng thái thư viện | Text badge | Chỉ đọc | "Đang mở cửa 07:30–20:00 (T2–T7)" / "Đang đóng cửa" (BR-37) |

#### Main Flow

1. Người dùng nhập thông tin và bấm Đăng nhập.

2. Hệ thống gọi POST /auth/login; server kiểm tra tồn tại và băm mật khẩu.

3. Thành công: cấp JWT, reset bộ đếm đăng nhập sai, điều hướng theo vai trò — Reader → SCR-04, Librarian → SCR-11, Admin → SCR-18.

4. Menu Sidebar được dựng theo vai trò (FR-AUTH-05).

#### Alternative / Exception Flow

- Sai thông tin: toast "Sai thông tin đăng nhập", tăng bộ đếm lần sai (FR-AUTH-02).

- Đủ 5 lần sai liên tiếp: tài khoản chuyển Locked, gửi thông báo cho Admin, các lần sau vẫn báo lỗi khóa (FR-AUTH-03, BR-28).

- Tài khoản Locked: "Tài khoản của bạn đã bị khóa. Vui lòng liên hệ Admin/Thủ thư" (BR-29).

- Người dùng bấm Quên mật khẩu → SCR-03.

#### Validation & Messages

| Điều kiện | Thời điểm | Thông báo | BR |
| :-: | :-: | :-: | :-: |
| Thiếu email/mật khẩu | On blur | Thiếu thông tin / Vui lòng kiểm tra lại biểu mẫu | BR-45 |
| Email sai định dạng | On submit | Email không hợp lệ | BR-26 |
| 5 lần sai liên tiếp | Server | Khóa tài khoản + thông báo Admin | BR-28 |

#### Prototype

#### C.2.2 Register Reader (Đăng ký tài khoản độc giả)

| Screen | SCR-02 – Register Reader (Đăng ký tài khoản độc giả) |
| :-: | :-: |
| Actor / Vai trò | Guest |
| Use case / FR | UC-02 / FR-AUTH-06 |
| Description | Cho phép sinh viên/giảng viên tự tạo tài khoản Reader. |
| Screen Access | Nút "Đăng ký" trên SCR-01. |

#### Elements

| Nhóm / Trường | Kiểu điều khiển | Ràng buộc | Mặc định / Ghi chú |
| :-: | :-: | :-: | :-: |
| Họ và tên | TextBox | Bắt buộc, ≤ 100 ký tự |  |
| Email | TextBox | Bắt buộc, đúng định dạng, UNIQUE | Kiểm tra trùng server-side (BR-26) |
| Số điện thoại | TextBox | Bắt buộc, 10–11 số |  |
| CCCD / Thẻ sinh viên | TextBox | Bắt buộc, UNIQUE (IdentityNumber) |  |
| Mật khẩu | PasswordBox | Bắt buộc, ≥ 8 ký tự | Đo độ mạnh realtime (BR-27) |
| Nhập lại mật khẩu | PasswordBox | Bắt buộc, khớp mật khẩu |  |
| Nút Đăng ký | Button | Disabled khi form chưa hợp lệ |  |

#### Main Flow

1. Người dùng điền biểu mẫu.

2. Hệ thống validate client rồi gọi POST /auth/register.

3. Server kiểm tra trùng Email và IdentityNumber.

4. Thành công: sinh UserCode tiền tố "22", mật khẩu băm BCrypt, tài khoản Active, toast mời đăng nhập, quay lại SCR-01.

#### Alternative / Exception Flow

- Email hoặc CCCD trùng: 409, đánh dấu lỗi ngay tại ô tương ứng.

- Gửi OTP kích hoạt (tùy chọn): hiển thị bước nhập OTP.

#### Validation & Messages

| Điều kiện | Thời điểm | Thông báo | BR |
| :-: | :-: | :-: | :-: |
| Mật khẩu < 8 ký tự | On blur | Mật khẩu tối thiểu 8 ký tự | BR-27 |
| Hai mật khẩu không khớp | On blur | Mật khẩu nhập lại không khớp | BR-27 |
| Email đã tồn tại | On submit | Email này đã được sử dụng | BR-26 |
| CCCD/Thẻ SV đã tồn tại | On submit | Giấy tờ này đã được sử dụng | BR-26 |

#### Prototype

#### C.2.3 Forgot Password – 3 bước (Khôi phục mật khẩu)

| Screen | SCR-03 – Forgot Password – 3 bước (Khôi phục mật khẩu) |
| :-: | :-: |
| Actor / Vai trò | Guest / Any |
| Use case / FR | UC-03 / FR-AUTH-07 |
| Description | Khôi phục mật khẩu qua OTP 6 chữ số gửi tới email. |
| Screen Access | Link "Quên mật khẩu" ở SCR-01. |

#### Elements

| Nhóm / Trường | Kiểu điều khiển | Ràng buộc | Mặc định / Ghi chú |
| :-: | :-: | :-: | :-: |
| Stepper 3 bước | Indicator | Email → OTP → Mật khẩu mới | Không cho nhảy tắt bước |
| Email | TextBox (b1) | Bắt buộc, phải tồn tại |  |
| OTP 6 số | 6 ô TextBox (b2) | Bắt buộc, đúng định dạng | Hiệu lực 5 phút, countdown hiển thị |
| Gửi lại OTP | Nút Quay lại (b2) | – | Không có nút gửi lại riêng: quay lại bước 1 và bấm "Gửi mã OTP"; OTP cũ bị thay bằng OTP mới (BR-31). [HIỆU CHỈNH D-22] |
| Mật khẩu mới / Nhập lại | PasswordBox (b3) | ≥ 8 ký tự, khớp nhau |  |

#### Main Flow

1. Nhập email → POST request-otp; server tạo OTP 6 số lưu PasswordResetOtps.

2. Nhập OTP → POST verify-otp; đúng thì cấp reset token một lần.

3. Nhập mật khẩu mới → POST reset; server băm BCrypt, vô hiệu OTP, ghi AuditLog PASSWORD_RESET.

4. Chuyển về SCR-01 kèm toast "Đổi mật khẩu thành công".

#### Alternative / Exception Flow

- OTP sai/hết hạn: thông báo, OTP bị loại, phải yêu cầu mã mới (BR-31).

- Email không tồn tại: thông báo chung "Không gửi được mã, vui lòng kiểm tra lại email" — không tiết lộ email nào đã đăng ký.

#### Validation & Messages

| Điều kiện | Thời điểm | Thông báo | BR |
| :-: | :-: | :-: | :-: |
| OTP quá 5 phút | On verify | Mã đã hết hạn, vui lòng gửi lại | BR-31 |
| OTP dùng lần 2 | On verify | Mã đã được sử dụng | BR-31 |
| Mật khẩu mới < 8 ký tự | On blur | Mật khẩu tối thiểu 8 ký tự | BR-27 |

#### Prototype

### C.3 Nhóm Reader

#### C.3.1 Reader Dashboard (Trang chủ độc giả)

| Screen | SCR-04 – Reader Dashboard (Trang chủ độc giả) |
| :-: | :-: |
| Actor / Vai trò | Reader |
| Use case / FR | UC-19 / FR-LOAN-04 |
| Description | Tổng quan cá nhân: đang mượn x/5, đơn đặt giữ, nợ phạt, sách sắp đến hạn, sách mới nhập. |
| Screen Access | Sau khi đăng nhập với vai trò Reader. |

#### Elements

| Nhóm / Trường | Kiểu điều khiển | Ràng buộc | Mặc định / Ghi chú |
| :-: | :-: | :-: | :-: |
| 4 thẻ KPI | Card | Chỉ đọc | Đang mượn x/5 · Đơn giữ · Nợ phạt · Sắp đến hạn |
| Thanh hạn mức | ProgressBar | x/5 | Đỏ khi x = 5 (BR-01) |
| Danh sách "Sắp đến hạn trả" | List | Tối đa 5 dòng | Còn ≤ 3 ngày highlight cảnh báo |
| Danh sách "Sách mới nhập" | Grid | Tối đa 5 bìa | Hiện với tiêu đề "Sách nổi bật"; với API lấy `NewArrivals` của dashboard. Bấm → SCR-06. [HIỆU CHỈNH D-22] |
| Thao tác nhanh | Button group | – | Tra cứu · Đơn giữ · Sách của tôi |

#### Main Flow

1. Reader mở app → SCR-04.

2. GET /dashboard/reader tải KPI và hai danh sách.

3. Bấm một thẻ → màn hình tương ứng SCR-07/SCR-08/SCR-05.

#### Alternative / Exception Flow

- Không có sách đang mượn: empty state "Bạn chưa mượn cuốn nào" kèm nút Tra cứu (FR-UI-04).

#### Prototype

#### C.3.2 Browse Catalog (Tra cứu & Lọc sách)

| Screen | SCR-05 – Browse Catalog (Tra cứu & Lọc sách) |
| :-: | :-: |
| Actor / Vai trò | Reader, Librarian |
| Use case / FR | UC-05 / FR-CAT-01…03, 06 |
| Description | Tìm kiếm và lọc danh mục sách, hiển thị lưới hoặc bảng kèm phân trang. |
| Screen Access | Sidebar → "Tra cứu"; hoặc ô lọc nhanh trên Topbar (SCR-23). |

#### Elements

| Nhóm / Trường | Kiểu điều khiển | Ràng buộc | Mặc định / Ghi chú |
| :-: | :-: | :-: | :-: |
| Ô từ khóa | SearchBox | Bỏ dấu tiếng Việt, không phân biệt hoa thường | Tìm theo tên sách, tác giả, ISBN có/không gạch |
| Lọc thể loại | MultiSelect | – | Danh mục Category |
| Lọc trạng thái | Chips | Sẵn sàng / Còn ít / Hết sách | Suy từ N (BR-08) |
| Chế độ hiển thị | Toggle Lưới/Bảng | – | Nhớ lựa chọn theo người dùng |
| Số dòng/trang | ComboBox | 4 · 8 · 24 | Mặc định 8 (FR-CAT-03) |
| Kết quả | Card/List | Bìa, tên, tác giả, trạng thái, điểm | Tổng số kết quả hiển thị phía trên |
| Phân trang | Pager | – | Phía server |
| Nút "Xóa bộ lọc" | Button | – | Reset toàn bộ tiêu chí |

#### Main Flow

1. Người dùng gõ từ khóa → debounce 300 ms → GET /books.

2. Chọn bộ lọc → request mới, giữ từ khóa.

3. Bấm một kết quả → SCR-06.

#### Alternative / Exception Flow

- Không có kết quả: empty state gợi ý bỏ bộ lọc.

- Esc trong ô lọc nhanh: xóa bộ lọc của màn hình đang mở (FR-CAT-06).

#### Validation & Messages

| Điều kiện | Thời điểm | Thông báo | BR |
| :-: | :-: | :-: | :-: |
| Từ khóa < 2 ký tự | Debounce | Không gửi request, giữ danh sách hiện tại | NFR-02 |

#### Prototype

#### C.3.3 Book Detail (Chi tiết sách & Đặt giữ)

| Screen | SCR-06 – Book Detail (Chi tiết sách & Đặt giữ) |
| :-: | :-: |
| Actor / Vai trò | Reader (đặt giữ); Librarian (chỉ đọc) |
| Use case / FR | UC-06, UC-08, UC-09 / FR-CAT-04, FR-RES-01, FR-WISH-01, FR-REV-01,02 |
| Description | Thông tin thư mục đầy đủ, trạng thái tồn kho, nút đặt giữ, thêm yêu thích và khu vực đánh giá. |
| Screen Access | Bấm kết quả ở SCR-05 hoặc SCR-09. |

#### Elements

| Nhóm / Trường | Kiểu điều khiển | Ràng buộc | Mặc định / Ghi chú |
| :-: | :-: | :-: | :-: |
| Ảnh bìa | Image | – | Bìa mặc định nếu chưa có ảnh (BR-22) |
| Thông tin thư mục | Text | Chỉ đọc | Tác giả, ISBN, thể loại, năm XB, ký hiệu, vị trí kệ, tóm tắt |
| Bản sao | Counter | Chỉ đọc | Tổng bản sao · Tồn khả dụng |
| Trạng thái đầu sách | Badge | Chỉ đọc | Sẵn sàng / Còn ít / Hết sách (BR-08) |
| Điểm đánh giá | Star + số | Chỉ đọc | AVG 2 chữ số (BR-24) |
| Nút "Đặt giữ" | Button primary | Disabled khi N = 0 hoặc chưa đăng nhập Reader | Mở hộp thoại xác nhận (FR-RES-01) |
| Nút "Yêu thích" | IconButton (tim) | Toggle | FR-WISH-01 |
| Form đánh giá | Star + TextBox | Chỉ hiện khi đủ điều kiện BR-10 | Nhận xét bắt buộc, ≤ 1000 ký tự |
| Danh sách đánh giá | List | – | Phân trang 10 |

#### Main Flow

1. Reader xem chi tiết → GET /books/{id}.

2. Bấm "Đặt giữ" → hộp thoại "Bạn muốn giữ cuốn này 72 giờ tại quầy?" → xác nhận → POST /reservations.

3. Thành công: sinh mã RS-xxxx, toast + email xác nhận, đơn xuất hiện ở SCR-07.

4. Bấm tim → POST/DELETE wishlist.

#### Alternative / Exception Flow

- Bản sao cuối bị người khác lấy trước: 409 + thông báo BR-39, nút chuyển "Hết sách".

- Reader đang nợ phạt: 409 "Bạn đang nợ tiền phạt…" (BR-15).

- Đã có đơn Pending/Confirmed cho đầu sách: 409 "Bạn đang có đơn đặt giữ cho đầu sách này" (BR-15).

#### Validation & Messages

| Điều kiện | Thời điểm | Thông báo | BR |
| :-: | :-: | :-: | :-: |
| N = 0 | On load | Nút đặt giữ disabled, badge "Hết sách" | BR-08 |
| Chưa từng mượn–trả cuốn này | On load | Ẩn form đánh giá, hiện ghi chú "Chỉ dành cho độc giả đã trả sách" | BR-10 |
| Nhận xét trống khi đánh giá | On submit | Vui lòng nhập nhận xét | BR-24 |

#### Prototype

#### C.3.4 My Reservations (Sách đã đặt giữ)

| Screen | SCR-07 – My Reservations (Sách đã đặt giữ) |
| :-: | :-: |
| Actor / Vai trò | Reader |
| Use case / FR | UC-07 / FR-RES-03, 04 |
| Description | Danh sách đơn đặt giữ của độc giả kèm thời gian còn lại và nút hủy. |
| Screen Access | Sidebar → "Đơn đặt giữ"; hoặc link từ SCR-04. |

#### Elements

| Nhóm / Trường | Kiểu điều khiển | Ràng buộc | Mặc định / Ghi chú |
| :-: | :-: | :-: | :-: |
| Bảng đơn | DataGrid | Chỉ đọc | Mã RS-xxxx · Sách · Ngày đặt · Còn lại · Trạng thái |
| Đồng hồ đếm ngược | Text | Chỉ đọc | Đỏ khi còn < 12 giờ (BR-11) |
| Nút "Hủy" | Button | Chỉ hiện khi Pending/Confirmed | Hộp thoại xác nhận (FR-RES-04) |
| Bộ lọc trạng thái | 2 tab | – | "Đang hiệu lực" (Pending, Confirmed) và "Đã đóng" (Completed, Cancelled, Expired, Rejected), kèm số đơn. [HIỆU CHỈNH D-22] |

#### Main Flow

1. GET /reservations/me.

2. Bấm Hủy → xác nhận → DELETE /reservations/{id}.

3. Thành công: đơn Cancelled, tồn +1, toast "Đã hủy đặt giữ".

#### Alternative / Exception Flow

- Đơn đã Confirmed và độc giả đến quầy: thủ thư lập phiếu mượn, đơn → Completed (BR-13) — màn hình chỉ đọc.

- Job tự hủy khi quá 72 giờ → Expired (FR-RES-06).

#### Validation & Messages

| Điều kiện | Thời điểm | Thông báo | BR |
| :-: | :-: | :-: | :-: |
| Hủy đơn đã Completed/Expired | Server | 409 Không thể thao tác trên đơn đã kết thúc | BR-04 |

#### Prototype

#### C.3.5 My Loans: Đang mượn / Lịch sử / Tiền phạt

| Screen | SCR-08 – My Loans: Đang mượn / Lịch sử / Tiền phạt |
| :-: | :-: |
| Actor / Vai trò | Reader |
| Use case / FR | UC-12, UC-19 / FR-LOAN-01…03, FR-REN-01 |
| Description | Ba tab theo dõi sách đang mượn, lịch sử mượn–trả và các khoản phạt. |
| Screen Access | Sidebar → "Sách của tôi". |

#### Elements

| Nhóm / Trường | Kiểu điều khiển | Ràng buộc | Mặc định / Ghi chú |
| :-: | :-: | :-: | :-: |
| Tab "Đang mượn" | TabItem | – | Ngày mượn, hạn trả, số lần gia hạn, cảnh báo quá hạn |
| Nút "Gia hạn" | Button | Disabled khi không đủ BR-03 | Tooltip nêu lý do bị chặn |
| Tab "Lịch sử" | DataGrid | – | Ngày mượn/trả, phạt, trạng thái; link "Đánh giá" → SCR-06 |
| Tab "Tiền phạt" | DataGrid | – | Lý do, số tiền, trạng thái Đã thu/Chưa thu |
| Tổng nợ | Card | Chỉ đọc | Đỏ khi > 0 (BR-05) |

#### Main Flow

1. GET /loans/me?state=active và /fines/me.

2. Reader bấm "Gia hạn" → xác nhận → POST /loans/{id}/renew.

3. Thành công: DueDate +7 ngày, RenewCount = 1, toast hiển thị hạn mới.

#### Alternative / Exception Flow

- Không đủ điều kiện: 409 RENEWAL_LIMIT_REACHED / LOAN_OVERDUE / BOOK_RESERVED_BY_OTHERS / READER_HAS_UNPAID_FINES, nút bị vô hiệu hóa kèm lý do (BR-03).

- Độc giả bấm link đánh giá từ lịch sử → SCR-06 với form review mở sẵn (FR-LOAN-02).

#### Validation & Messages

| Điều kiện | Thời điểm | Thông báo | BR |
| :-: | :-: | :-: | :-: |
| RenewCount ≥ 1 | On load | Nút disabled, chú thích "Đã gia hạn 1 lần" | BR-03 |
| Đang quá hạn | On load | Nút disabled, chú thích "Sách đã quá hạn" | BR-03 |
| Còn nợ phạt | On load | Nút disabled, chú thích "Vui lòng thanh toán phạt" | BR-03, BR-05 |
| Đầu sách có đơn giữ khác | On load | Nút disabled, chú thích "Có người đang đặt giữ" | BR-03 |

#### Prototype

#### C.3.6 Wishlist (Danh sách yêu thích)

| Screen | SCR-09 – Wishlist (Danh sách yêu thích) |
| :-: | :-: |
| Actor / Vai trò | Reader |
| Use case / FR | UC-08 / FR-WISH-02 |
| Description | Lưới sách đã lưu, bỏ yêu thích và đi tới chi tiết. |
| Screen Access | Sidebar → "Yêu thích". |

#### Elements

| Nhóm / Trường | Kiểu điều khiển | Ràng buộc | Mặc định / Ghi chú |
| :-: | :-: | :-: | :-: |
| Lưới sách | Card grid | – | Bìa, tên, trạng thái tồn |
| Nút bỏ yêu thích | IconButton | – | Bấm trực tiếp, không cần xác nhận |
| Sắp xếp | Cố định | – | Theo tên sách A–Z; không có ô chọn sắp xếp. [HIỆU CHỈNH D-22] |

#### Main Flow

1. GET /wishlist/me.

2. Bấm tim → DELETE, thẻ biến mất kèm toast "Đã bỏ khỏi yêu thích" + Undo 5 giây.

#### Alternative / Exception Flow

- Danh sách trống: empty state minh họa + nút "Tra cứu sách" (FR-UI-04).

#### Prototype

#### C.3.7 Account (Tài khoản của tôi)

| Screen | SCR-10 – Account (Tài khoản của tôi) |
| :-: | :-: |
| Actor / Vai trò | Reader |
| Use case / FR | UC-18 / FR-ACC-01, 02 |
| Description | Xem và cập nhật hồ sơ cá nhân, đổi mật khẩu. |
| Screen Access | Topbar → avatar → "Tài khoản". |

#### Elements

| Nhóm / Trường | Kiểu điều khiển | Ràng buộc | Mặc định / Ghi chú |
| :-: | :-: | :-: | :-: |
| Họ tên, SĐT | TextBox | Bắt buộc khi sửa | Email và CCCD chỉ đọc (định danh) |
| Email, Mã người dùng | Text | Chỉ đọc | UserCode là mã thẻ (BR-26) |
| Form đổi mật khẩu | 3 PasswordBox | Mật khẩu hiện tại, mới, nhập lại | ≥ 8 ký tự (BR-27) |

#### Main Flow

1. GET /account/me → hiển thị.

2. Sửa → PATCH /account/me → toast thành công.

3. Đổi mật khẩu → PUT /account/password → thu hồi mọi phiên khác.

#### Alternative / Exception Flow

- Mật khẩu hiện tại sai: 400 "Mật khẩu hiện tại không đúng".

#### Validation & Messages

| Điều kiện | Thời điểm | Thông báo | BR |
| :-: | :-: | :-: | :-: |
| Mật khẩu mới < 8 ký tự | On blur | Mật khẩu tối thiểu 8 ký tự | BR-27 |
| Mật khẩu mới trùng mật khẩu cũ | On submit | Mật khẩu mới không được trùng mật khẩu cũ | BR-27 |

#### Prototype

### C.4 Nhóm Librarian

#### C.4.1 Librarian Dashboard (Tổng quan thủ thư)

| Screen | SCR-11 – Librarian Dashboard (Tổng quan thủ thư) |
| :-: | :-: |
| Actor / Vai trò | Librarian |
| Use case / FR | UC-14, UC-16 / FR-RPT-01 |
| Description | Bảng điều khiển quầy: lượt mượn/trả hôm nay, đơn giữ chờ xác nhận, sách quá hạn, sách sắp hết kho. |
| Screen Access | Đăng nhập vai trò Librarian. |

#### Elements

| Nhóm / Trường | Kiểu điều khiển | Ràng buộc | Mặc định / Ghi chú |
| :-: | :-: | :-: | :-: |
| 4 thẻ KPI | Card | Chỉ đọc | Mượn hôm nay · Trả hôm nay · Đơn chờ xác nhận · Quá hạn |
| Hàng đợi đơn giữ | List | Tối đa 10 | Link "Xem tất cả" → SCR-14 |
| Sách sắp hết kho | List | N ≤ 3 | Badge "Còn ít" (BR-08) |
| Biểu đồ mượn/trả 7 ngày | Biểu đồ (`TrendChart`) | Chỉ đọc |  |

#### Main Flow

1. GET /dashboard/librarian.

2. Bấm một mục → màn hình tương ứng SCR-12/13/14/17.

#### Prototype

#### C.4.2 Counter Checkout (Mượn sách tại quầy)

| Screen | SCR-12 – Counter Checkout (Mượn sách tại quầy) |
| :-: | :-: |
| Actor / Vai trò | Librarian |
| Use case / FR | UC-10 / FR-DESK-01…03 |
| Description | Lập phiếu mượn bằng mã thẻ độc giả và quét mã vạch sách. |
| Screen Access | Sidebar → "Mượn tại quầy". |

#### Elements

| Nhóm / Trường | Kiểu điều khiển | Ràng buộc | Mặc định / Ghi chú |
| :-: | :-: | :-: | :-: |
| Ô mã thẻ | TextBox + Button | Bắt buộc trước khi quét | Focus sẵn khi mở màn hình |
| Thông tin độc giả | Panel | Chỉ đọc sau khi kiểm tra | Họ tên · đang mượn x/5 · nợ phạt · trạng thái |
| Ô quét barcode | TextBox | Chỉ mở sau khi thẻ hợp lệ | Enter = thêm vào phiếu (BR-12) |
| Phiếu tạm | DataGrid | Xóa từng dòng / Xóa tất cả | Barcode · Tên · Ký hiệu · Trạng thái |
| Nút "Xác nhận mượn" | Button primary | Disabled khi phiếu tạm trống | Hộp thoại xác nhận |
| Nút "In phiếu" | Button | Chỉ hiện sau khi mượn thành công | FR-DESK-03. Chưa hiện thực. [HIỆU CHỈNH D-22] |

#### Main Flow

1. Nhập mã thẻ → "Kiểm tra thẻ" → GET /counter/reader/{userCode}.

2. Quét từng barcode → POST /counter/scan; hệ thống kiểm tra tồn, giữ chỗ và hạn mức.

3. Bấm "Xác nhận mượn" → POST /counter/checkout trong một transaction.

4. Nhận Loan TX-xxxx, DueDate +14 ngày, trừ tồn kho (in phiếu chưa hiện thực).

#### Alternative / Exception Flow

- Thẻ Locked / đang nợ phạt / vượt hạn mức: từ chối ngay ở bước 1 với thông báo tương ứng (BR-29, BR-05, BR-12).

- Sách đang được người khác giữ: 409, dòng bị lỗi highlight đỏ.

- Bản sao Withdrawn (hỏng/mất): 409 "Bản sao ngừng lưu hành" (BR-18).

- Đến nhận đơn đặt giữ: thủ thư chọn "Mượn từ đơn giữ", đơn → Completed (BR-13).

#### Validation & Messages

| Điều kiện | Thời điểm | Thông báo | BR |
| :-: | :-: | :-: | :-: |
| Chưa kiểm tra thẻ mà đã quét | On scan | Vui lòng kiểm tra thẻ độc giả trước | BR-12 |
| Số dòng phiếu tạm = còn lại | On scan | Độc giả đã mượn x/5, chỉ được thêm tối đa y cuốn | BR-12 |
| ISBN không có bản khả dụng | On scan | Sách đã hết bản khả dụng | BR-08 |

#### Prototype

#### C.4.3 Counter Return (Trả sách & Thu phạt)

| Screen | SCR-13 – Counter Return (Trả sách & Thu phạt) |
| :-: | :-: |
| Actor / Vai trò | Librarian |
| Use case / FR | UC-11 / FR-DESK-04…07 |
| Description | Xử lý trả sách, tính phạt và thu tiền mặt. |
| Screen Access | Sidebar → "Trả sách". |

#### Elements

| Nhóm / Trường | Kiểu điều khiển | Ràng buộc | Mặc định / Ghi chú |
| :-: | :-: | :-: | :-: |
| Ô quét barcode trả | TextBox | Bắt buộc | Enter = truy vấn phiếu |
| Thông tin phiếu | Panel | Chỉ đọc | Độc giả · ngày mượn · hạn trả · số ngày trễ |
| Tình trạng sách | Radio 3 lựa chọn | Bắt buộc | Tốt / Hỏng / Mất (FR-DESK-06) |
| Bảng tính phạt | Panel | Chỉ đọc | Phạt quá hạn · Đền bù · Tổng thu |
| Nút "Xác nhận trả" | Button primary | – | Transaction (BR-38) |
| Nút "Đã thu tiền mặt" | Button | Chỉ hiện khi tổng > 0 | Hộp thoại xác nhận (BR-16) |
| Nút "In biên nhận" | Button | – | FR-DESK-07. Chưa hiện thực. [HIỆU CHỈNH D-22] |

#### Main Flow

1. Quét barcode → GET /counter/return/{barcode} (BR-17).

2. Chọn tình trạng → GET …/calculation xem trước tiền phạt.

3. Bấm "Xác nhận trả" → POST /counter/return; cập nhật Loan, BookCopy, tồn kho, tạo Fine.

4. Nếu có phạt, bấm "Đã thu tiền mặt" → PUT /fines/{id}/collect → Paid, ghi PaidAt và CollectedBy.

5. Ghi AuditLog thu phạt (in biên nhận chưa hiện thực).

#### Alternative / Exception Flow

- Barcode không có phiếu đang mượn: 404 "Không tìm thấy phiếu mượn".

- Chọn Hỏng/Mất: bản sao → Withdrawn, không cộng tồn (BR-18).

- Chưa thu tiền: Fine giữ Unpaid, độc giả tiếp tục bị khóa mượn (BR-05, BR-16).

#### Validation & Messages

| Điều kiện | Thời điểm | Thông báo | BR |
| :-: | :-: | :-: | :-: |
| Chưa chọn tình trạng | On submit | Vui lòng chọn tình trạng sách | BR-45 |
| Fine.Amount = 0 | Server | Không tạo khoản phạt 0 đồng | BR-40 |

#### Prototype

#### C.4.4 Reservation Requests (Đơn đặt giữ tại quầy)

| Screen | SCR-14 – Reservation Requests (Đơn đặt giữ tại quầy) |
| :-: | :-: |
| Actor / Vai trò | Librarian |
| Use case / FR | UC-16 / FR-RES-05 |
| Description | Hàng đợi đơn đặt giữ chờ xác nhận; thủ thư xác nhận hoặc từ chối. |
| Screen Access | Sidebar → "Đơn đặt giữ"; hoặc link từ SCR-11. |

#### Elements

| Nhóm / Trường | Kiểu điều khiển | Ràng buộc | Mặc định / Ghi chú |
| :-: | :-: | :-: | :-: |
| Bảng đơn | DataGrid | Chỉ đọc | Mã RS · Độc giả · Sách · Ngày đặt · Còn lại |
| Bộ lọc | Không có | – | Hàng đợi hiện đơn của mọi độc giả, đơn chờ xác nhận lên đầu; tab hiển thị số đơn Pending. [HIỆU CHỈNH D-22] |
| Nút "Xác nhận" | Button | Chỉ khi Pending | Giữ bản sao cho độc giả (BR-14) |
| Nút "Từ chối" | Button | Chỉ khi Pending | Bắt buộc nhập lý do |

#### Main Flow

1. GET /reservations?status=Pending.

2. Xác nhận → PUT …/confirm → Confirmed, độc giả nhận notification.

3. Từ chối → nhập lý do → PUT …/reject → Rejected, hoàn tồn +1, gửi email cho độc giả.

#### Alternative / Exception Flow

- Không còn bản khả dụng tại thời điểm xác nhận: 409, đề nghị từ chối kèm lý do.

- Đơn đã hết hạn (job chạy song song): 409 "Đơn đã hết hạn".

#### Validation & Messages

| Điều kiện | Thời điểm | Thông báo | BR |
| :-: | :-: | :-: | :-: |
| Từ chối không nhập lý do | On submit | Vui lòng nhập lý do từ chối | BR-45 |

#### Prototype

#### C.4.5 Book Inventory (Quản lý kho sách)

| Screen | SCR-15 – Book Inventory (Quản lý kho sách) |
| :-: | :-: |
| Actor / Vai trò | Librarian |
| Use case / FR | UC-13 / FR-BOOK-01, 06, 07, 08 |
| Description | Danh mục kho sách kèm thống kê, tìm kiếm, xuất CSV và xóa mềm (import chưa hiện thực). |
| Screen Access | Sidebar → "Kho sách". |

#### Elements

| Nhóm / Trường | Kiểu điều khiển | Ràng buộc | Mặc định / Ghi chú |
| :-: | :-: | :-: | :-: |
| 4 thẻ thống kê | Card | Chỉ đọc | Tổng bản sao · Khả dụng · Đang mượn/giữ · Hỏng/mất |
| Ô tìm + lọc | SearchBox + Select | – | Theo thể loại và tồn kho |
| Bảng sách | DataGrid | Chỉ đọc | Bìa nhỏ · Tên · ISBN · Tác giả · Tổng · Còn · Trạng thái |
| Cột thao tác | IconButton | – | Sửa → SCR-16 · Thêm bản sao · Xóa mềm |
| Nút "Import" | Button | – | Chưa hiện thực (FR-BOOK-06). [HIỆU CHỈNH D-22] |
| Nút "Xuất CSV" | Button | – | Xuất CSV (UTF-8 có BOM) mọi đầu sách khớp bộ lọc hiện tại, không phân trang, cột cố định: Tên sách, ISBN, Tác giả, Thể loại, Tổng bản, Khả dụng, Vị trí. Chưa có Excel và chọn cột (FR-BOOK-07). [HIỆU CHỈNH D-22] |

#### Main Flow

1. GET /inventory/books?stats=1.

2. Import: chưa hiện thực (FR-BOOK-06).

3. Xuất CSV: chọn nơi lưu file → client lấy toàn bộ kết quả theo bộ lọc qua `GET /api/books/search` và ghi file.

4. Xóa mềm: xác nhận → DELETE /books/{id} → IsActive = false (BR-21).

#### Alternative / Exception Flow

- File vượt 10 MB hoặc sai định dạng: 400 "File vượt quá 10 MB" (BR-23).

- Dòng thiếu ISBN: bỏ qua, hiển thị "Dòng 12: thiếu ISBN" trong preview (BR-23).

- Đầu sách đã có lịch sử mượn: không xóa cứng, chỉ vô hiệu hóa (BR-21).

#### Validation & Messages

| Điều kiện | Thời điểm | Thông báo | BR |
| :-: | :-: | :-: | :-: |
| Import file ≠ .xlsx/.xls/.csv | On select | Định dạng không được hỗ trợ | BR-23 (khi có chức năng import) |
| Cột bắt buộc thiếu | Preview | Liệt kê từng dòng lỗi trước khi nhập | BR-23 |

#### Prototype

#### C.4.6 Add / Edit Book (Thêm, sửa sách & nhập bản sao)

| Screen | SCR-16 – Add / Edit Book (Thêm, sửa sách & nhập bản sao) |
| :-: | :-: |
| Actor / Vai trò | Librarian |
| Use case / FR | UC-13 / FR-BOOK-02…05 |
| Description | Biểu mẫu thư mục, tải ảnh bìa, thêm bản sao và tạo thể loại nhanh. |
| Screen Access | Nút "Thêm sách" ở SCR-15 hoặc icon "Sửa" trên dòng. |

#### Elements

| Nhóm / Trường | Kiểu điều khiển | Ràng buộc | Mặc định / Ghi chú |
| :-: | :-: | :-: | :-: |
| ISBN | TextBox + nút Tra cứu | Bắt buộc, UNIQUE | Tra cứu tự điền và khóa các trường thư mục (BR-20) |
| Tên sách, Tác giả, Thể loại | TextBox / Select | Bắt buộc |  |
| Năm XB, Nhà XB, Giá, Ký hiệu, Vị trí kệ | TextBox | Tùy chọn (Giá bắt buộc khi tính đền bù) |  |
| Ảnh bìa | File picker | JPG/PNG/WEBP ≤ 5 MB | Đổi ảnh / Xóa ảnh (BR-22) |
| Thêm thể loại mới | Inline form | – | FR-BOOK-05 |
| Khối "Nhập bản sao" | Group | Chỉ hiện khi sửa | Số lượng · Tình trạng · Tầng · Kệ · Barcode bắt đầu |
| Bảng bản sao hiện có | DataGrid | Chỉ đọc | Barcode · Tình trạng · Trạng thái |

#### Main Flow

1. Nhập ISBN → bấm Tra cứu.

2. ISBN đã tồn tại: form chuyển sang chế độ "chỉ thêm bản sao", trường thư mục bị khóa (BR-20).

3. ISBN mới: nhập thư mục → POST /books.

4. Nhập bản sao: n số lượng + barcode đầu → POST /books/{id}/copies, hệ thống sinh n mã liên tiếp (BR-19).

5. Tải ảnh → PUT /books/{id}/cover.

#### Alternative / Exception Flow

- ISBN trùng khi tạo mới: 409 "ISBN này đã có trong danh mục, chỉ thêm bản sao".

- Barcode đầu trùng: 409, đánh dấu ô barcode đầu.

#### Validation & Messages

| Điều kiện | Thời điểm | Thông báo | BR |
| :-: | :-: | :-: | :-: |
| Thiếu Tên/Tác giả/Thể loại/ISBN | On submit | Thiếu thông tin / Vui lòng kiểm tra lại biểu mẫu | BR-45 |
| ISBN trùng | On submit | ISBN này đã có trong danh mục | BR-20 |
| Ảnh > 5 MB | On select | Ảnh vượt quá 5 MB | BR-22 |
| Barcode đầu đã tồn tại | On submit | Mã vạch bắt đầu đã được sử dụng | BR-19 |

#### Prototype

#### C.4.7 Reports & Analytics (Báo cáo thống kê)

| Screen | SCR-17 – Reports & Analytics (Báo cáo thống kê) |
| :-: | :-: |
| Actor / Vai trò | Librarian, Admin |
| Use case / FR | UC-14 / FR-RPT-03…05 |
| Description | Báo cáo theo kỳ với KPI, biểu đồ xu hướng, top sách, danh sách quá hạn và doanh thu phạt; xuất CSV (PDF/Excel chưa hiện thực). |
| Screen Access | Sidebar → "Báo cáo". |

#### Elements

| Nhóm / Trường | Kiểu điều khiển | Ràng buộc | Mặc định / Ghi chú |
| :-: | :-: | :-: | :-: |
| Chọn kỳ | Segmented | Bắt buộc | 3 tháng / 6 tháng / Năm nay (FR-RPT-03) |
| 4 thẻ KPI | Card | Chỉ đọc | Lượt mượn · Sách quá hạn · Doanh thu phạt · So sánh kỳ trước |
| Biểu đồ xu hướng mượn/trả | Biểu đồ đường (`TrendChart`) | Chỉ đọc | Trục tung = số phiếu, trục hoành = tháng |
| Top sách mượn nhiều | Bar + bảng | Chỉ đọc | Top 10, có % và số lượt |
| Danh sách sách quá hạn | DataGrid | Chỉ đọc | Độc giả · Ngày quá hạn · Số ngày · Tiền phạt tạm |
| Biểu đồ doanh thu phạt | Biểu đồ cột (`TrendChart`) | Chỉ đọc | Theo tháng |
| Nút "Xuất CSV" (xuất báo cáo) | Button | Có dữ liệu kỳ đang xem | Xuất CSV (UTF-8 có BOM) toàn bộ báo cáo của kỳ đang chọn: KPI, xu hướng, top sách, sách quá hạn, doanh thu phạt. Chưa có PDF/Excel và chọn nội dung (FR-RPT-05). [HIỆU CHỈNH D-22] |

#### Main Flow

1. Chọn kỳ → gọi song song /reports/summary, /reports/loan-trend, /reports/top-books, /reports/overdue, /reports/fine-revenue.

2. KPI hiển thị kèm % so sánh kỳ trước (mũi tên tăng/giảm).

3. Bấm "Xuất CSV" → chọn nơi lưu → client ghi file CSV từ dữ liệu báo cáo đang hiển thị (`GET /api/reports/summary`).

#### Alternative / Exception Flow

- Kỳ chưa có dữ liệu: empty state "Chưa có dữ liệu cho kỳ đã chọn" (FR-UI-04).

- Librarian chỉ xem báo cáo thuộc phạm vi được phân quyền; Admin xem toàn hệ thống.

#### Validation & Messages

| Điều kiện | Thời điểm | Thông báo | BR |
| :-: | :-: | :-: | :-: |
| Kỳ trống | On change | Vui lòng chọn kỳ báo cáo | BR-45 |
| Không ghi được file | Client | Toast lỗi "Không ghi được file…", không đóng màn hình | – |

#### Prototype

### C.5 Nhóm Admin

#### C.5.1 Admin Dashboard (Tổng quan quản trị)

| Screen | SCR-18 – Admin Dashboard (Tổng quan quản trị) |
| :-: | :-: |
| Actor / Vai trò | Admin |
| Use case / FR | UC-14 / FR-RPT-02 |
| Description | Chỉ số vận hành: số người dùng, tài khoản bị khóa, phạt thu tháng, lượt mượn tháng, hoạt động gần đây. |
| Screen Access | Đăng nhập vai trò Admin. |

#### Elements

| Nhóm / Trường | Kiểu điều khiển | Ràng buộc | Mặc định / Ghi chú |
| :-: | :-: | :-: | :-: |
| 4 thẻ KPI | Card | Chỉ đọc | Tổng user · Đang khóa · Phạt thu tháng · Lượt mượn tháng |
| Biểu đồ theo tháng | Biểu đồ (`TrendChart`) | Chỉ đọc | 12 tháng gần nhất |
| Hoạt động gần đây | List | Tối đa 10 | Link → SCR-20 tab Audit Log |

#### Main Flow

1. GET /dashboard/admin.

2. Bấm "Tài khoản đang khóa" → SCR-19 với bộ lọc status=Locked.

#### Prototype

#### C.5.2 User Management (Quản lý người dùng)

| Screen | SCR-19 – User Management (Quản lý người dùng) |
| :-: | :-: |
| Actor / Vai trò | Admin |
| Use case / FR | UC-04 / FR-USER-01…04 |
| Description | Danh sách người dùng, tạo tài khoản, đổi vai trò, khóa/mở khóa kèm lý do. |
| Screen Access | Sidebar → "Người dùng". |

#### Elements

| Nhóm / Trường | Kiểu điều khiển | Ràng buộc | Mặc định / Ghi chú |
| :-: | :-: | :-: | :-: |
| Tìm + lọc | SearchBox + Select | – | Theo mã/tên/email; lọc vai trò và trạng thái; phân trang server |
| Bảng người dùng | DataGrid | Chỉ đọc | UserCode · Họ tên · Email · Vai trò · Trạng thái · Đang mượn |
| Nút "Tạo mới" | Button | – | Mở form người dùng |
| Form tạo người dùng | Dialog | Họ tên, Email, Vai trò, Mật khẩu tạm ≥ 8 | Checkbox "Gửi email kích hoạt" (BR-33) |
| Nút "Đổi vai trò" | Select | Chỉ Admin | Hiệu lực từ lần xác thực kế (BR-34) |
| Công tắc Khóa | Toggle | Lý do bắt buộc khi khóa | Không khóa được chính mình (BR-30) |

#### Main Flow

1. GET /users.

2. Tạo mới → POST /users; server sinh UserCode theo tiền tố 22/NV/AD (BR-33).

3. Đổi vai trò → PUT /users/{id}/role, ghi AuditLog ROLE_CHANGE.

4. Khóa → nhập lý do → PUT /users/{id}/lock; mở khóa → PUT …/unlock.

#### Alternative / Exception Flow

- Admin cố tự khóa: 409 "Không thể tự khóa tài khoản Admin đang đăng nhập" (BR-30).

- Người dùng bị khóa đang có phiên: server từ chối request kế tiếp với 403 ACCOUNT_LOCKED.

#### Validation & Messages

| Điều kiện | Thời điểm | Thông báo | BR |
| :-: | :-: | :-: | :-: |
| Mật khẩu tạm < 8 ký tự | On submit | Mật khẩu tạm tối thiểu 8 ký tự | BR-27 |
| Lý do khóa trống | On submit | Vui lòng nhập lý do khóa | BR-30 |
| Email trùng | On submit | Email này đã được sử dụng | BR-26 |

#### Prototype

#### C.5.3 System Configuration: Tham số / SMTP / Audit Log

| Screen | SCR-20 – System Configuration: Tham số / SMTP / Audit Log |
| :-: | :-: |
| Actor / Vai trò | Admin |
| Use case / FR | UC-15 / FR-CFG-01…03 |
| Description | Ba tab cấu hình tham số nghiệp vụ, SMTP và tra cứu nhật ký kiểm toán. |
| Screen Access | Sidebar → "Cấu hình". |

#### Elements

| Nhóm / Trường | Kiểu điều khiển | Ràng buộc | Mặc định / Ghi chú |
| :-: | :-: | :-: | :-: |
| Tab "Tham số" | 4 NumericUpDown | MaxBooks, LoanDays, FineRate, ReserveHours | Hiệu lực cho giao dịch kế tiếp (BR-35) |
| Tab "SMTP" | Form | Server, Port, Email gửi, App Password, SSL/TLS | App Password chỉ ghi, không đọc lại (NFR-05) |
| Nút "Gửi email thử" | Button | – | FR-CFG-02 |
| Tab "Audit Log" | DataGrid | Chỉ đọc | Thời gian · Người dùng · Hành động · Đối tượng |
| Bộ lọc log | Date picker + Select | – | Theo from/to, user, action |

#### Main Flow

1. GET /config → hiển thị tham số hiện hành.

2. Sửa và lưu → PUT /config; toast "Đã áp dụng cho giao dịch tiếp theo"; ghi AuditLog CONFIG_CHANGE.

3. SMTP: lưu → PUT /config/smtp; bấm "Gửi email thử" → POST /config/smtp/test.

4. Audit: đặt bộ lọc → GET /audit-logs.

#### Alternative / Exception Flow

- Không có nút sửa/xóa trên Audit Log (chỉ ghi thêm — BR-36).

- Tham số ngoài khoảng hợp lệ: 400, không lưu.

#### Validation & Messages

| Điều kiện | Thời điểm | Thông báo | BR |
| :-: | :-: | :-: | :-: |
| MaxBooks ≤ 0 hoặc > 50 | On submit | Giá trị không hợp lệ | BR-35 |
| FineRate < 0 | On submit | Không thể nhận số tiền âm | BR-40 |
| Port SMTP sai | On submit | Cổng không hợp lệ | BR-45 |

#### Prototype

### C.6 Nhóm dùng chung

#### C.6.1 Notification Drawer (Ngăn thông báo)

| Screen | SCR-21 – Notification Drawer (Ngăn thông báo) |
| :-: | :-: |
| Actor / Vai trò | Reader, Librarian, Admin |
| Use case / FR | UC-17 / FR-NTF-01, 02 |
| Description | Ngăn trượt bên phải hiển thị thông báo in-app, lọc và đánh dấu đã đọc. |
| Screen Access | Bấm chuông trên Topbar (SCR-23). |

#### Elements

| Nhóm / Trường | Kiểu điều khiển | Ràng buộc | Mặc định / Ghi chú |
| :-: | :-: | :-: | :-: |
| Chuông + badge | IconButton + Badge | Chỉ đọc | Số chưa đọc (BR-25) |
| Tab lọc | Chips | – | Tất cả / Chưa đọc |
| Dòng thông báo | List | 4 mức màu | Lỗi/Quan trọng gắn nhãn "Quan trọng" |
| Nút "Đọc tất cả" | Button | – | FR-NTF-02 |

#### Main Flow

1. GET /notifications.

2. Bấm một thông báo → PUT …/read rồi điều hướng tới màn hình liên quan (SCR-07, SCR-08, SCR-14…).

3. Bấm "Đọc tất cả" → PUT /notifications/read-all, badge về 0.

#### Alternative / Exception Flow

- Không có thông báo: empty state "Chưa có thông báo nào".

#### Prototype

#### C.6.2 Profile Modal (Hồ sơ cá nhân nhân viên)

| Screen | SCR-22 – Profile Modal (Hồ sơ cá nhân nhân viên) |
| :-: | :-: |
| Actor / Vai trò | Librarian, Admin |
| Use case / FR | UC-18 / FR-ACC-01 |
| Description | Hộp thoại hồ sơ nhanh cho nhân viên, không rời màn hình đang làm. |
| Screen Access | Topbar → avatar → "Hồ sơ" (khi đang ở màn hình nghiệp vụ). |

#### Elements

| Nhóm / Trường | Kiểu điều khiển | Ràng buộc | Mặc định / Ghi chú |
| :-: | :-: | :-: | :-: |
| Avatar + họ tên + vai trò | Panel | Chỉ đọc |  |
| SĐT | TextBox | Sửa được |  |
| Nút "Đổi mật khẩu" | Button | – | Mở form 3 ô mật khẩu |
| Nút "Đăng xuất" | Button | – | Hủy phiên (FR-AUTH-05) |

#### Main Flow

1. Mở modal → PATCH /account/me khi lưu → toast "Đã cập nhật hồ sơ".

#### Alternative / Exception Flow

- Reader dùng SCR-10 thay vì modal này.

#### Prototype

#### C.6.3 App Shell: Sidebar, Topbar, Theme

| Screen | SCR-23 – App Shell: Sidebar, Topbar, Theme |
| :-: | :-: |
| Actor / Vai trò | All |
| Use case / FR | UC-01, UC-05 / FR-UI-01, 02, FR-CAT-06 |
| Description | Khung ứng dụng chứa mọi màn hình nội dung; điều hướng và các điều khiển toàn cục. |
| Screen Access | Tự động sau khi đăng nhập. |

#### Elements

| Nhóm / Trường | Kiểu điều khiển | Ràng buộc | Mặc định / Ghi chú |
| :-: | :-: | :-: | :-: |
| Sidebar | Menu | Chỉ mục theo vai trò | Thu gọn/mở rộng; lưu trạng thái |
| Ô lọc nhanh | SearchBox | – | Áp dụng cho nội dung màn hình đang mở; Esc để xóa (FR-CAT-06) |
| Công tắc sáng/tối | Toggle | – | FR-UI-01 |
| Chuông thông báo | IconButton | – | Mở SCR-21 |
| Menu người dùng | Dropdown | – | Hồ sơ · Tài khoản · Đăng xuất |
| Vùng nội dung | ContentControl | – | Host màn hình SCR-04…SCR-22 |
| Vùng toast | Overlay phải | – | FR-UI-03 |

#### Main Flow

1. Sau đăng nhập, shell dựng menu từ claim role.

2. Chọn menu → điều hướng màn hình, giữ sidebar/topbar.

3. Thu gọn sidebar bằng nút trên thanh trên cùng; cửa sổ rộng tối thiểu 1100 px (NFR-12, D-21).

#### Alternative / Exception Flow

- Token hết hạn khi đang ở màn hình bất kỳ: 401 → toast và chuyển về SCR-01, giữ lại route để quay về sau khi đăng nhập lại.

#### Prototype

## C.7 Ánh xạ màn hình, use case và file cài đặt

**[HIỆU CHỈNH D-22]** Cập nhật theo `src/LIBERO` ngày 21/12/2026. Mọi màn hình đã nối API thật qua cờ `Use*` trong `libero.settings.json`; tắt cờ thì dùng mock.

| SCR | Màn hình | UC | File WPF | Trạng thái |
| :-: | :-: | :-: | :-: | :-: |
| 01 | Sign In | UC-01 | Views/Auth/AuthView.xaml, LoginFormView.xaml, OpeningHoursPanel.xaml | Đã có |
| 02 | Register Reader | UC-02 | Views/Auth/RegisterFormView.xaml (tab trong AuthView) | Đã có |
| 03 | Forgot Password 3 bước | UC-03 | Views/Auth/ForgotPasswordView.xaml | Đã có |
| 04 | Reader Dashboard | UC-19 | Views/Reader/ReaderDashboardView.xaml | Đã có |
| 05 | Browse Catalog | UC-05 | Views/Reader/BrowseBooksView.xaml | Đã có (lưới/bảng, 4/8/24 dòng) |
| 06 | Book Detail | UC-06/08/09 | Views/Reader/BookDetailView.xaml | Đã có (đặt giữ, yêu thích, đánh giá) |
| 07 | My Reservations | UC-07 | Views/Reader/ReservationsView.xaml | Đã có |
| 08 | My Loans | UC-12/19 | Views/Reader/MyLoansView.xaml | Đã có (Đang mượn, Lịch sử, Tiền phạt) |
| 09 | Wishlist | UC-08 | Views/Reader/WishlistView.xaml | Đã có |
| 10 | Account | UC-18 | Views/Reader/AccountView.xaml | Đã có |
| 11 | Librarian Dashboard | UC-14/16 | Views/Librarian/LibrarianDashboardView.xaml | Đã có |
| 12 | Counter Checkout | UC-10 | Views/Librarian/DeskView.xaml (tab Mượn sách) → BorrowDeskView.xaml | Đã có, chưa có in phiếu |
| 13 | Counter Return | UC-11 | Views/Librarian/DeskView.xaml (tab Trả sách) → ReturnDeskView.xaml | Đã có, chưa có in biên nhận |
| 14 | Reservation Requests | UC-16 | Views/Librarian/DeskView.xaml (tab Đơn đặt giữ) → ReservationQueueView.xaml | Đã có |
| 15 | Book Inventory | UC-13 | Views/Librarian/ManageBooksView.xaml, Views/Dialogs/BookCopiesDialogView.xaml | Đã có, xuất CSV; chưa có import |
| 16 | Add/Edit Book | UC-13 | Views/Librarian/AddEditBookView.xaml | Đã có |
| 17 | Reports | UC-14 | Views/Reports/ReportsView.xaml | Đã có, xuất CSV; chưa có PDF/Excel |
| 18 | Admin Dashboard | UC-14 | Views/Admin/AdminDashboardView.xaml | Đã có |
| 19 | User Management | UC-04 | Views/Admin/UserManagementView.xaml, Views/Dialogs/UserEditorDialogView.xaml, LockReasonDialogView.xaml | Đã có |
| 20 | System Config + Audit | UC-15 | Views/Admin/SystemConfigView.xaml (3 tab) | Đã có |
| 21 | Notification Drawer | UC-17 | Views/Shell/NotificationDrawerView.xaml | Đã có |
| 22 | Profile Modal | UC-18 | Views/Dialogs/StaffProfileDialogView.xaml (Thủ thư, Admin); Độc giả dùng SCR-10 | Đã có |
| 23 | App Shell | UC-01 | MainWindow.xaml, Views/Shell/SidebarView.xaml, TopBarView.xaml, TitleBarView.xaml, UserMenuView.xaml, ToastView.xaml, DialogOverlayView.xaml | Đã có |

---
<sub>[← Phụ lục B. Nhật ký quyết định hiệu chỉnh](phu-luc-b-nhat-ky-quyet-dinh-hieu-chinh.md) | [Phụ lục D. Câu hỏi mở cần nhóm xác nhận →](phu-luc-d-cau-hoi-mo-can-nhom-xac-nhan.md)</sub>
