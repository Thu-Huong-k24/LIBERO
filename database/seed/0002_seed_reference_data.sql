-- LIBERO reference/config seed (v1.1 - audited)
-- Safe to re-run: every insert is ON CONFLICT DO NOTHING (existing rows, including values edited by an Admin, are never overwritten).
-- No admin account, SMTP credential or default password is seeded. Create the first Admin through the API bootstrap
-- (environment variables LIBERO_BOOTSTRAP_ADMIN_EMAIL / LIBERO_BOOTSTRAP_ADMIN_PASSWORD, decision D-A5).
-- Demo data for development lives in database/dev-seed (never run it on production).
-- Run with UTF-8 client encoding:  PGCLIENTENCODING=UTF8
SET client_encoding = 'UTF8';
BEGIN;

INSERT INTO categories(category_name, description) VALUES
 ('Văn học', 'Văn học Việt Nam và thế giới'),
 ('Khoa học', 'Khoa học tự nhiên và ứng dụng'),
 ('Công nghệ thông tin', 'Lập trình, phần mềm, dữ liệu và hệ thống'),
 ('Kinh tế', 'Kinh tế, quản trị và tài chính'),
 ('Ngoại ngữ', 'Ngôn ngữ và tài liệu học ngoại ngữ')
ON CONFLICT DO NOTHING;

-- Keys MaxBooks, LoanDays, FineRate, ReserveHours are the Contracts BusinessParametersDto fields (BR-35).
-- Smtp* / SmtpEnableSsl map to SmtpSettingsDto; OpenTime/CloseTime feed LibraryHoursDto (BR-37, decision D-13).
-- Keys marked PROVISIONAL are not fixed by the requirement documents.
INSERT INTO system_configs(config_key, config_value, description, is_secret) VALUES
 ('MaxBooks', '5'::jsonb, 'Số bản sách tối đa một độc giả được mượn cùng lúc (BR-01)', FALSE),
 ('LoanDays', '14'::jsonb, 'Số ngày mượn mặc định (BR-02)', FALSE),
 ('FineRate', '5000'::jsonb, 'Tiền phạt quá hạn mỗi ngày cho mỗi cuốn, VND (BR-05)', FALSE),
 ('ReserveHours', '72'::jsonb, 'Thời gian giữ sách, giờ (BR-04)', FALSE),
 ('CompensationRate', '1.0'::jsonb, 'Tỷ lệ bồi thường giá sách khi hỏng/mất (BR-06: 100%)', FALSE),
 ('CompensationFixedFee', '20000'::jsonb, 'Phí cố định cộng vào bồi thường hỏng/mất, VND (BR-06)', FALSE),
 ('OtpTtlMinutes', '5'::jsonb, 'Thời hạn OTP khôi phục mật khẩu, phút (BR-31)', FALSE),
 ('OtpMaxAttempts', '5'::jsonb, 'PROVISIONAL: số lần nhập sai OTP tối đa trước khi OTP bị vô hiệu (tài liệu chưa quy định)', FALSE),
 ('MaxFailedLoginAttempts', '5'::jsonb, 'Số lần đăng nhập sai liên tiếp trước khi khóa tài khoản (BR-28)', FALSE),
 ('ReservationExpiryJobMinutes', '15'::jsonb, 'Chu kỳ kiểm tra đơn đặt giữ hết hạn, phút (UC-20)', FALSE),
 ('ReservationExpiryReminderHours', '12'::jsonb, 'Gửi nhắc khi đơn đặt giữ còn số giờ này (BR-11)', FALSE),
 ('LoanDueReminderDays', '2'::jsonb, 'Gửi nhắc trước hạn trả số ngày này (BR-11)', FALSE),
 ('OpenTime', '"07:30"'::jsonb, 'Giờ mở cửa thư viện, HH:mm (BR-37)', FALSE),
 ('CloseTime', '"20:00"'::jsonb, 'Giờ đóng cửa thư viện, HH:mm (BR-37)', FALSE),
 ('SmtpHost', '""'::jsonb, 'SMTP server; cấu hình qua trang Admin', FALSE),
 ('SmtpPort', '587'::jsonb, 'SMTP port', FALSE),
 ('SmtpSenderEmail', '""'::jsonb, 'Địa chỉ gửi email', FALSE),
 ('SmtpEnableSsl', 'true'::jsonb, 'Bật SSL/TLS khi gửi email (UC-15)', FALSE),
 ('SmtpPasswordEncrypted', '""'::jsonb, 'Mật khẩu ứng dụng SMTP đã mã hóa ở tầng ứng dụng; không lưu plaintext', TRUE)
ON CONFLICT (config_key) DO NOTHING;

COMMIT;
