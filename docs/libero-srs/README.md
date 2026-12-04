# LIBERO – Đặc tả yêu cầu phần mềm tổng hợp (SRS v1.0)

Hệ thống quản lý thư viện trực tuyến **LIBERO** – đồ án môn *Kiểm chứng phần mềm*, UIT. GVHD: Nguyễn Thị Thanh Trúc.
Nhóm: 24520085 Bùi Hồ Trúc Anh · 24520638 Bùi Thị Thu Hương · 24520812 Đỗ Đăng Khoa · 24520675 Nguyễn Gia Huy.

Bản này hợp nhất SRS, SDD, Use Case Specification, Business Rule, Vision & Scope và List of requirements thành một đặc tả duy nhất, đã sửa các mâu thuẫn logic (xem `docs/phu-luc-b-*.md`). Bản Word đầy đủ: [`LIBERO_SRS.docx`](LIBERO_SRS.docx).

## Mục lục
1. [1. Giới thiệu](docs/01-gioi-thieu.md)
2. [2. Yêu cầu kinh doanh](docs/02-yeu-cau-kinh-doanh.md)
3. [3. Mô tả tổng quan](docs/03-mo-ta-tong-quan.md)
4. [4. Quy tắc nghiệp vụ](docs/04-quy-tac-nghiep-vu.md)
5. [5. Đặc tả Use Case](docs/05-dac-ta-use-case.md)
6. [6. Yêu cầu chức năng](docs/06-yeu-cau-chuc-nang.md)
7. [7. Yêu cầu giao diện bên ngoài](docs/07-yeu-cau-giao-dien-ben-ngoai.md)
8. [8. Yêu cầu dữ liệu](docs/08-yeu-cau-du-lieu.md)
9. [9. Thiết kế quy trình xử lý](docs/09-thiet-ke-quy-trinh-xu-ly.md)
10. [10. Yêu cầu phi chức năng](docs/10-yeu-cau-phi-chuc-nang.md)
11. [11. Tiêu chí chấp nhận](docs/11-tieu-chi-chap-nhan.md)
12. [12. Ma trận truy vết](docs/12-ma-tran-truy-vet.md)
13. [Phụ lục A. Bảng thuật ngữ](docs/phu-luc-a-bang-thuat-ngu.md)
14. [Phụ lục B. Nhật ký quyết định hiệu chỉnh](docs/phu-luc-b-nhat-ky-quyet-dinh-hieu-chinh.md)
15. [Phụ lục C. Đặc tả màn hình giao diện](docs/phu-luc-c-dac-ta-man-hinh-giao-dien.md)
16. [Phụ lục D. Câu hỏi mở cần nhóm xác nhận](docs/phu-luc-d-cau-hoi-mo-can-nhom-xac-nhan.md)

## Dành cho agent: cách đọc và truy vết
Xem [`AGENTS.md`](AGENTS.md). Tóm tắt: mọi yêu cầu có mã định danh (FR, BR, UC, DR, NFR, AC, SCR, ERR_*); điểm vào truy vết là [`docs/12-ma-tran-truy-vet.md`](docs/12-ma-tran-truy-vet.md).

## Cấu trúc thư mục
- `docs/*.md`: từng chương, đánh số theo thứ tự đọc.
- `docs/diagrams-src/*.mmd`: mã Mermaid của 20 sơ đồ (cũng nhúng trực tiếp trong chương, GitHub tự render).
- `docs/assets/`: ảnh PNG của sơ đồ và sơ đồ use case gốc.
