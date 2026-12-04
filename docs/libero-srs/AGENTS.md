# Hướng dẫn cho AI agent

Tài liệu nguồn sự thật về yêu cầu của LIBERO nằm trong `docs/`. Hãy đọc theo cách sau.

## Thứ tự đọc
1. `docs/01-gioi-thieu.md` (quy ước, bảng tiền tố mã định danh) và `docs/03-mo-ta-tong-quan.md` (kiến trúc).
2. `docs/04-*` (Business Rule BR-01…BR-45) và `docs/05-*` (Use Case UC-01…UC-20).
3. `docs/06-*` (FR), `docs/07-*` (giao diện, REST API, mã lỗi), `docs/08-*` (CSDL).
4. `docs/12-*` để truy vết giữa các loại mã.

## Quy ước mã định danh
`BO` mục tiêu · `BR` quy tắc nghiệp vụ · `UC` use case · `FR-<nhóm>-nn` yêu cầu chức năng · `SCR` màn hình · `DR` dữ liệu · `NFR` phi chức năng · `AC` tiêu chí chấp nhận · `AD` quyết định kiến trúc · `D-nn` quyết định hiệu chỉnh (Phụ lục B).

## Quy tắc khi dùng tài liệu
- Công thức nghiệp vụ chỉ có một nguồn: mục 4.4. Không tự suy ra công thức khác.
- Số ngày quá hạn tính theo ngày lịch Asia/Ho_Chi_Minh (D-05).
- API: tiền tố `/api/v1`, hợp đồng ở mục 7.4; mã lỗi ở mục 7.5.
- Mục có nhãn **[BỔ SUNG]** hoặc **[HIỆU CHỈNH]** khác tài liệu gốc; lý do ở Phụ lục B, điểm còn chờ nhóm xác nhận ở Phụ lục D.
- Khi viết test case hoặc code, ghi mã FR/BR/UC liên quan vào tên test hoặc commit để giữ khả năng truy vết.
- Sơ đồ Mermaid nằm trong khối ```mermaid```; mã gốc ở `docs/diagrams-src/`.
