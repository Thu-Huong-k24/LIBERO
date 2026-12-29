# Unit Test Cases

Nguồn: `885ce6cd-Unit_Test_Case.xlsx` — 15 sheet (đã bỏ sheet mẫu Example), được chuyển từ Excel sang Markdown.

Ghi chú: hình ảnh nhúng trong workbook không được đưa vào file này.

## Mục lục
- [Guidleline](#guidleline)
- [Cover](#cover)
- [FunctionList](#functionlist)
- [GetStatus](#getstatus)
- [BorrowCheck](#borrowcheck)
- [OverdueDays](#overduedays)
- [SettleReturn](#settlereturn)
- [RenewEval](#reneweval)
- [GenBarcodes](#genbarcodes)
- [EvalOtp](#evalotp)
- [IsValidEmail](#isvalidemail)
- [IsValidPhone](#isvalidphone)
- [RememberedLogin](#rememberedlogin)
- [Test Report](#test-report)

## Guidleline

| Guideline to make and understand Unit Test Case |
|---|
| |
| 1. Overview |
| - In the template, Unit test cases are based on functions. Each sheet presents test cases for one function. |
| - Cover: General information of the project and Unit Test cases |
| - FunctionList: The list of Classes and Functions in the document. <br>     + To control that the number of Unit TC meets customer's requirement or the norm, user should fill value for  <br>     'Normal number of Test cases/KLOC'. |
| + Click on Function link to open the related Test cases of the function.  <br>     Note: You should create new Function sheet before creating the link |
| - Test Report: provive the overview results of Functions Unit test: Test coverage, Test successful coverage <br>    (Summary, for normal/abnormal/boundary cases) |
| Note:  Should check the formula of "Sub Total" if you add more functions |
| |
| 2. Content in Test function sheet |
| 2.1 Combination of test cases. |
| - To verify that number of Unit TC meets customer's requirement or not. User has to fill number LOC of tested function and fill value of 'Normal number test cases/KLOC' item in FunctionList sheet, which is required by customer or normal value. The number of lacked TC is shown in 'Lack of test cases' item. |
| - If the number of Unit TC does not meet the requirement, creator should explain the reasons. |
| - If the number of  'Normal number test cases/KLOC' item in FunctionList sheet is not recorded, the number in 'Lack of test cases' is not calculated. |
| |
| 2.2 Condition and confirmation of Test cases. |
| Each test case is the combination of condition and confirmation. |
| a. Condition: |
| - Condition is combination of precondition and values of inputs. |
| - Precondition: it is setting condition that must exist before execution of the test case. <br>                    Example: file A is precondition for the test case that needs to access file A. |
| - Values of inputs: it includes 3 types of values: normal, boundary and abnormal. |
| . Normal values are values of inputs used mainly and usually to ensure the function works. |
| . Boundary values are limited values that contain upper and lower values. |
| . Abnormal values are non-expected values. And normally it processes exception cases. |
| - For examples: |
| Input value belongs to 5<= input <=10. |
| . 6,7,8,9 are normal values. |
| . 5, 10 are boundary values. |
| . -1, 11,... are abnormal values. |
| b. Confirmation: |
| - It is combination of expected result to check output of each function. <br>          If the results are the same with confirmation, the test case is passed, other case it is failed. |
| - Confirmation can include: |
| + Output result of the function. |
| + Output log messages in log file. |
| + Output screen message... |
| c. Type of test cases and result: |
| - Type of test case: It includes normal, boundary and abnormal test cases. User selects the type based on the type of input data. |
| - Test case result: the actual output results comparing with the Confirmation.<br>                 P for Passed and F for Failed cases.<br>          It can 'OK' or 'NG' (it depends on habit of the teams or customers) |
| |
| 2.3. Other items: |
| - Function Code: it is ID of the function and updated automatically according to FunctionList sheet. |
| - Function Name: it is name  of the function and updated automatically according to FunctionList sheet. |
| - Created By: Name of creator. |
| - Executed By: Name of person who executes the unit test |
| - Lines of code: Number of Code line of the function. |
| - Test requirement: Brief description about requirements which are tested in this function, it is not mandatory. |

## Cover

|  | UNIT TEST CASE |  |  |  |  |
|---|---|---|---|---|---|
| | | | | | |
| Project Name | LIBERO – Online Library Management System (LMS) |  |  | Creator | Group 17 |
| Project Code | LIBERO-LMS |  |  | Reviewer/Approver | ThS. Nguyễn Thị Thanh Trúc |
| Document Code | LIBERO-LMS_UTC_v1.0 |  |  | Issue Date | 21/12/2026 |
|  |  |  |  | Version | 1.1 |
| | | | | | |
| | | | | | |
| Record of change |  |  |  |  |  |
| Effective Date | Version | Change Item | *A,D,M | Change description | Reference |
| 16/12/2026 | 1.0 | All | A | Xây dựng và thực thi tự động 66 Unit Test Case (NUnit) cho các quy tắc nghiệp vụ và kiểm tra đầu vào của hệ thống LIBERO | SRS LIBERO, BACKEND_PRODUCT_BACKLOG.md, LIBERO.NUnitTests |
| 21/12/2026 | 1.1 | FunctionList, RememberedLogin, Test Report | A | Bổ sung 6 unit test cho FileRememberedLoginStore (PR #57, FR-AUTH-04, DEF-02) và chạy lại toàn bộ 72 test trên origin/master 8b196d0 | PR #57, LIBERO.NUnitTests |
| 29/12/2026 | 1.2 | IsValidEmail, IsValidPhone, Test Report | M | Sửa FormValidation (DFID001–004), chạy lại 72/72 pass; dọn sheet RememberedLogin và Example | Nhánh test/lab-gap-coverage |

**Ghi chú trên ô:**
- `D11`: *A: Add   M: Modify   D: Delete

## FunctionList

|  |  |  |  | UNIT TEST CASE LIST |  |  |  |
|---|---|---|---|---|---|---|---|
| | | | | | | | |
| Project Name |  |  |  | LIBERO – Online Library Management System (LMS) |  |  |  |
| Project Code |  |  |  | LIBERO-LMS |  |  |  |
| Normal number of Test cases/KLOC |  |  |  | 100 |  |  |  |
| Test Environment Setup Description |  |  |  | 1. OS: Windows 11 / .NET 10.0 SDK (net10.0-windows, UseWPF=true)<br>2. Test Framework: NUnit 3.14.0, NUnit3TestAdapter 4.5.0, Microsoft.NET.Test.Sdk 17.8.0<br>3. Runners: dotnet test (VSTest) & NUnit.ConsoleRunner.NetCore 3.22.0<br>4. SUT Assemblies: LIBERO.Api.dll, LIBERO.Contracts.dll, LIBERO.dll |  |  |  |
| | | | | | | | |
| | | | | | | | |
| No | Requirement<br>Name | Class Name | Function Name | Function Code(Optional) | Sheet Name | Description | Pre-Condition |
| 1 | FR-CAT-05 / BR-08: Trạng thái hiển thị đầu sách | BookAvailabilityRules | GetStatus | GetStatus | GetStatus | Phân loại BookAvailabilityStatus theo số bản khả dụng N: N > 3 -> Available; 1 <= N <= 3 -> Limited; N <= 0 -> Unavailable | Không yêu cầu DB; nhận tham số availableCopies kiểu int |
| 2 | FR-CIR-01 / BR-07 / BR-12: Kiểm tra điều kiện mượn sách | BorrowEligibility | Check | BorrowCheck | BorrowCheck | Kiểm tra điều kiện mượn theo thứ tự ưu tiên D-04: Locked -> UnpaidFines -> OverdueLoans -> MaxBooks (mặc định 5) | BusinessParameters.Default (MaxBooks = 5) |
| 3 | FR-CIR-02 / BR-05 / D-05: Tính số ngày quá hạn và tiền phạt trễ | LoanRules | OverdueDays & LateFine | OverdueDays | OverdueDays | Tính OverdueDays theo ngày lịch giờ Việt Nam (UTC+7) và LateFine = OverdueDays * FineRate | FineRate = 5.000 VNĐ/ngày; múi giờ Asia/Ho_Chi_Minh (UTC+7) |
| 4 | FR-CIR-02 / BR-05 / BR-06 / BR-09: Quyết toán trả sách và tình trạng bản sao | FineRules | SettleReturn | SettleReturn | SettleReturn | Tính tổng phạt trả sách (quá hạn + đền bù BookPrice + 20.000đ) và chuyển trạng thái bản sao (Available +1 / Withdrawn 0) | FineRate = 5.000 VNĐ/ngày; ProcessingFee = 20.000 VNĐ |
| 5 | FR-CIR-03 / BR-03: Đánh giá điều kiện gia hạn phiếu mượn | RenewalRules | Evaluate | RenewEval | RenewEval | Kiểm tra 4 điều kiện gia hạn (+7 ngày, tối đa 1 lần, chưa quá hạn, không nợ phạt, không có người khác đặt giữ) | MaxRenewals = 1; RenewDays = 7 |
| 6 | FR-CAT-03 / BR-19: Sinh dãy mã vạch liên tiếp khi nhập kho | BarcodeSequence | TryGenerate | GenBarcodes | GenBarcodes | Sinh dãy count mã vạch liên tiếp giữ zero-padding (tối đa 1000 bản/lần, độ dài <= maxLength) | MaxCount = 1000; ValidationLimits.BarcodeMaxLength = 50 |
| 7 | FR-ACC-03 / BR-31 / D-09: Đánh giá lần nhập OTP khôi phục mật khẩu | PasswordResetRules | EvaluateAttempt | EvalOtp | EvalOtp | Kiểm tra OTP 6 số, hiệu lực 5 phút, tối đa 4 lần sai (lần sai thứ 5 vô hiệu hóa OTP và đặt ConsumedAt) | OtpTtl = 5 phút; MaxFailedAttempts = 5; OtpHash băm BCrypt |
| 8 | FR-ACC-01 / BR-26: Kiểm tra định dạng email phía WPF client | FormValidation | IsValidEmail | IsValidEmail | IsValidEmail | Kiểm tra tính hợp lệ của email trên form WPF (phải nhất quán với EmailAddressRules và ValidationLimits.EmailMaxLength = 100) | ValidationLimits.EmailMaxLength = 100 |
| 9 | FR-ACC-01 / SDD §3.3: Kiểm tra định dạng số điện thoại phía WPF client | FormValidation | IsValidPhone | IsValidPhone | IsValidPhone | Kiểm tra số điện thoại 9..15 chữ số sau khi bỏ khoảng trắng (phải đồng bộ với ProfileRules.PhonePattern ^\d{9,15}$) | ValidationLimits.PhoneMaxLength = 15; ProfileRules.PhonePattern = ^\d{9,15}$ |
| 10 | FR-AUTH-04 / DEF-02: Ghi nhớ tên đăng nhập phía WPF client | FileRememberedLoginStore | Load / Save / Clear | RememberedLogin | RememberedLogin | Lưu tên đăng nhập vào %LOCALAPPDATA%\LIBERO\remembered-login.json (chỉ UserName, không mật khẩu/token), tự trim, bỏ qua JSON hỏng, xóa file khi rỗng hoặc Clear | Dùng file tạm cô lập trong %TEMP% cho từng test |

## GetStatus

| Function Code |  | GetStatus |  |  | Function Name |  |  |  |  |  | GetStatus |  |  |  |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| Created By |  | Group 17 |  |  | Executed By |  |  |  |  |  | Group 17 (NUnit 3.14.0) |  |  |  |
| Lines  of code |  | 17 |  |  | Lack of test cases |  |  |  |  |  | -5.3 |  |  |  |
| Test requirement |  | Kiểm thử phân loại trạng thái khả dụng của đầu sách theo BR-08 (BookAvailabilityRules.GetStatus) |  |  |  |  |  |  |  |  |  |  |  |  |
| Passed |  | Failed |  |  | Untested |  |  |  |  |  | N/A/B |  |  | Total Test Cases |
| 7 |  | 0 |  |  | 0 |  |  |  |  |  | 2 | 1 | 4 | 7 |
| | | | | | | | | | | | | | | |
|  |  |  |  |  | UTCID01 | UTCID02 | UTCID03 | UTCID04 | UTCID05 | UTCID06 | UTCID07 |  |  |  |
| Condition | availableCopies |  |  |  |  |  |  |  |  |  |  |  |  |  |
|  |  |  | 5 (> 3) |  | O |  |  |  |  |  |  |  |  |  |
|  |  |  | 4 (biên > 3) |  |  | O |  |  |  |  |  |  |  |  |
|  |  |  | 3 (biên trên Limited) |  |  |  | O |  |  |  |  |  |  |  |
|  |  |  | 2 (1..3) |  |  |  |  | O |  |  |  |  |  |  |
|  |  |  | 1 (biên dưới Limited) |  |  |  |  |  | O |  |  |  |  |  |
|  |  |  | 0 (biên hết sách) |  |  |  |  |  |  | O |  |  |  |  |
|  |  |  | -1 (số âm) |  |  |  |  |  |  |  | O |  |  |  |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| Confirm | Return |  |  |  |  |  |  |  |  |  |  |  |  |  |
|  |  |  | Available |  | O | O |  |  |  |  |  |  |  |  |
|  |  |  | Limited |  |  |  | O | O | O |  |  |  |  |  |
|  |  |  | Unavailable |  |  |  |  |  |  | O | O |  |  |  |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| Result | Type(N : Normal, A : Abnormal, B : Boundary) |  |  |  | N | B | B | N | B | B | A |  |  |  |
|  | Passed/Failed |  |  |  | P | P | P | P | P | P | P |  |  |  |
|  | Executed Date |  |  |  | 2026-12-16 | 2026-12-16 | 2026-12-16 | 2026-12-16 | 2026-12-16 | 2026-12-16 | 2026-12-16 |  |  |  |
|  | Defect ID |  |  |  |  |  |  |  |  |  |  |  |  |  |

**Ghi chú trên ô:**
- `A5`: Not mandatory
- `C10`: Not mandatory

## BorrowCheck

| Function Code |  | BorrowCheck |  |  | Function Name |  |  |  |  |  | Check |  |  |  |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| Created By |  | Group 17 |  |  | Executed By |  |  |  |  |  | Group 17 (NUnit 3.14.0) |  |  |  |
| Lines  of code |  | 36 |  |  | Lack of test cases |  |  |  |  |  | -5.4 |  |  |  |
| Test requirement |  | Kiểm thử thứ tự ưu tiên kiểm tra điều kiện mượn tại quầy theo BR-07, BR-12 (BorrowEligibility.Check) |  |  |  |  |  |  |  |  |  |  |  |  |
| Passed |  | Failed |  |  | Untested |  |  |  |  |  | N/A/B |  |  | Total Test Cases |
| 9 |  | 0 |  |  | 0 |  |  |  |  |  | 1 | 5 | 3 | 9 |
| | | | | | | | | | | | | | | |
|  |  |  |  |  | UTCID01 | UTCID02 | UTCID03 | UTCID04 | UTCID05 | UTCID06 | UTCID07 | UTCID08 | UTCID09 |  |
| Condition | Status |  |  |  |  |  |  |  |  |  |  |  |  |  |
|  |  |  | Active |  | O | O |  | O | O | O | O | O | O |  |
|  |  |  | Locked |  |  |  | O |  |  |  |  |  |  |  |
|  | ActiveLoanCount |  |  |  |  |  |  |  |  |  |  |  |  |  |
|  |  |  | 0..2 (< MaxBooks) |  | O |  |  | O | O |  |  | O | O |  |
|  |  |  | 4 (cận MaxBooks=5) |  |  | O |  |  |  |  | O |  |  |  |
|  |  |  | 5 (đạt MaxBooks) |  |  |  | O |  |  | O |  |  |  |  |
|  | OverdueLoanCount |  |  |  |  |  |  |  |  |  |  |  |  |  |
|  |  |  | 0 |  | O | O |  |  | O |  | O | O | O |  |
|  |  |  | >= 1 (1..2) |  |  |  | O | O |  | O |  |  |  |  |
|  | UnpaidFineAmount |  |  |  |  |  |  |  |  |  |  |  |  |  |
|  |  |  | 0 |  | O | O |  |  |  | O | O | O | O |  |
|  |  |  | 1 (biên > 0) |  |  |  |  |  | O |  |  |  |  |  |
|  |  |  | > 0 (15.000 / 50.000) |  |  |  | O | O |  |  |  |  |  |  |
|  | requestedCount |  |  |  |  |  |  |  |  |  |  |  |  |  |
|  |  |  | 1 (4+1=5 hoặc kiểm tra thẻ) |  |  | O | O | O | O | O |  |  |  |  |
|  |  |  | 2 (hợp lệ / vượt nếu Active=4) |  | O |  |  |  |  |  | O |  |  |  |
|  |  |  | 0 (<= 0) |  |  |  |  |  |  |  |  | O |  |  |
|  |  |  | -1 (< 0) |  |  |  |  |  |  |  |  |  | O |  |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| Confirm | Return |  |  |  |  |  |  |  |  |  |  |  |  |  |
|  |  |  | null (Đủ điều kiện) |  | O | O |  |  |  |  |  |  |  |  |
|  |  |  | ACCOUNT_LOCKED |  |  |  | O |  |  |  |  |  |  |  |
|  |  |  | READER_HAS_UNPAID_FINES |  |  |  |  | O | O |  |  |  |  |  |
|  |  |  | READER_HAS_OVERDUE_LOANS |  |  |  |  |  |  | O |  |  |  |  |
|  |  |  | LOAN_LIMIT_EXCEEDED |  |  |  |  |  |  |  | O |  |  |  |
|  | Exception |  |  |  |  |  |  |  |  |  |  |  |  |  |
|  |  |  | ArgumentOutOfRangeException |  |  |  |  |  |  |  |  | O | O |  |
| Result | Type(N : Normal, A : Abnormal, B : Boundary) |  |  |  | N | B | A | A | B | A | B | A | A |  |
|  | Passed/Failed |  |  |  | P | P | P | P | P | P | P | P | P |  |
|  | Executed Date |  |  |  | 2026-12-16 | 2026-12-16 | 2026-12-16 | 2026-12-16 | 2026-12-16 | 2026-12-16 | 2026-12-16 | 2026-12-16 | 2026-12-16 |  |
|  | Defect ID |  |  |  |  |  |  |  |  |  |  |  |  |  |

**Ghi chú trên ô:**
- `A5`: Not mandatory
- `C10`: Not mandatory

## OverdueDays

| Function Code |  | OverdueDays |  |  | Function Name |  |  |  |  |  | OverdueDays & LateFine |  |  |  |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| Created By |  | Group 17 |  |  | Executed By |  |  |  |  |  | Group 17 (NUnit 3.14.0) |  |  |  |
| Lines  of code |  | 44 |  |  | Lack of test cases |  |  |  |  |  | -2.5999999999999996 |  |  |  |
| Test requirement |  | Kiểm thử tính số ngày quá hạn theo lịch Việt Nam UTC+7 và tiền phạt trễ (LoanRules.OverdueDays / LateFine) |  |  |  |  |  |  |  |  |  |  |  |  |
| Passed |  | Failed |  |  | Untested |  |  |  |  |  | N/A/B |  |  | Total Test Cases |
| 7 |  | 0 |  |  | 0 |  |  |  |  |  | 4 | 1 | 2 | 7 |
| | | | | | | | | | | | | | | |
|  |  |  |  |  | UTCID01 | UTCID02 | UTCID03 | UTCID04 | UTCID05 | UTCID06 | UTCID07 |  |  |  |
| Condition | DueDate |  |  |  |  |  |  |  |  |  |  |  |  |  |
|  |  |  | 10/12 09:00 VN |  | O |  |  |  |  |  |  |  |  |  |
|  |  |  | 10/12 17:00 VN |  |  | O |  |  |  |  |  |  |  |  |
|  |  |  | 09/12 18:00Z (10/12 01:00 VN) |  |  |  | O |  |  |  |  |  |  |  |
|  |  |  | 10/12 23:59:59 VN |  |  |  |  | O |  |  |  |  |  |  |
|  |  |  | 10/12 10:00 VN |  |  |  |  |  | O | O |  |  |  |  |
|  |  |  | N/A |  |  |  |  |  |  |  | O |  |  |  |
|  | ReturnedAt |  |  |  |  |  |  |  |  |  |  |  |  |  |
|  |  |  | 10/12 23:59:59 VN |  | O |  |  |  |  |  |  |  |  |  |
|  |  |  | 08/12 10:00 VN |  |  | O |  |  |  |  |  |  |  |  |
|  |  |  | 10/12 15:00Z (10/12 22:00 VN) |  |  |  | O |  |  |  |  |  |  |  |
|  |  |  | 11/12 00:00:01 VN |  |  |  |  | O |  |  |  |  |  |  |
|  |  |  | 13/12 08:00 VN |  |  |  |  |  | O |  |  |  |  |  |
|  |  |  | 13/12 10:00 VN |  |  |  |  |  |  | O |  |  |  |  |
|  |  |  | N/A |  |  |  |  |  |  |  | O |  |  |  |
|  | LateFineParam |  |  |  |  |  |  |  |  |  |  |  |  |  |
|  |  |  | N/A |  | O | O | O | O | O |  |  |  |  |  |
|  |  |  | FineRate = 5.000 |  |  |  |  |  |  | O |  |  |  |  |
|  |  |  | overdueDays = -1 |  |  |  |  |  |  |  | O |  |  |  |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| Confirm | Return |  |  |  |  |  |  |  |  |  |  |  |  |  |
|  |  |  | 0 ngày |  | O | O | O |  |  |  |  |  |  |  |
|  |  |  | 1 ngày |  |  |  |  | O |  |  |  |  |  |  |
|  |  |  | 3 ngày |  |  |  |  |  | O |  |  |  |  |  |
|  |  |  | 15.000 VNĐ |  |  |  |  |  |  | O |  |  |  |  |
|  | Exception |  |  |  |  |  |  |  |  |  |  |  |  |  |
|  |  |  | ArgumentOutOfRangeException |  |  |  |  |  |  |  | O |  |  |  |
| | | | | | | | | | | | | | | |
| Result | Type(N : Normal, A : Abnormal, B : Boundary) |  |  |  | N | N | B | B | N | N | A |  |  |  |
|  | Passed/Failed |  |  |  | P | P | P | P | P | P | P |  |  |  |
|  | Executed Date |  |  |  | 2026-12-16 | 2026-12-16 | 2026-12-16 | 2026-12-16 | 2026-12-16 | 2026-12-16 | 2026-12-16 |  |  |  |
|  | Defect ID |  |  |  |  |  |  |  |  |  |  |  |  |  |

**Ghi chú trên ô:**
- `A5`: Not mandatory
- `C10`: Not mandatory

## SettleReturn

| Function Code |  | SettleReturn |  |  | Function Name |  |  |  |  |  | SettleReturn |  |  |  |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| Created By |  | Group 17 |  |  | Executed By |  |  |  |  |  | Group 17 (NUnit 3.14.0) |  |  |  |
| Lines  of code |  | 61 |  |  | Lack of test cases |  |  |  |  |  | -1.9000000000000004 |  |  |  |
| Test requirement |  | Kiểm thử quyết toán trả sách và chuyển trạng thái bản sao theo BR-05, BR-06, BR-09, BR-18 (FineRules.SettleReturn) |  |  |  |  |  |  |  |  |  |  |  |  |
| Passed |  | Failed |  |  | Untested |  |  |  |  |  | N/A/B |  |  | Total Test Cases |
| 8 |  | 0 |  |  | 0 |  |  |  |  |  | 6 | 1 | 1 | 8 |
| | | | | | | | | | | | | | | |
|  |  |  |  |  | UTCID01 | UTCID02 | UTCID03 | UTCID04 | UTCID05 | UTCID06 | UTCID07 | UTCID08 |  |  |
| Condition | Trễ hạn |  |  |  |  |  |  |  |  |  |  |  |  |  |
|  |  |  | 0 ngày (đúng hạn) |  | O |  | O |  | O |  | O | O |  |  |
|  |  |  | 2 ngày |  |  |  |  |  |  | O |  |  |  |  |
|  |  |  | 3 ngày |  |  | O |  | O |  |  |  |  |  |  |
|  | Condition |  |  |  |  |  |  |  |  |  |  |  |  |  |
|  |  |  | Good |  | O | O |  |  |  |  |  |  |  |  |
|  |  |  | Damaged |  |  |  | O | O |  |  | O | O |  |  |
|  |  |  | Lost |  |  |  |  |  | O | O |  |  |  |  |
|  | BookPrice |  |  |  |  |  |  |  |  |  |  |  |  |  |
|  |  |  | 380.000 |  | O | O | O | O |  |  |  |  |  |  |
|  |  |  | 120.000 |  |  |  |  |  | O |  |  |  |  |  |
|  |  |  | 100.000 |  |  |  |  |  |  | O |  |  |  |  |
|  |  |  | 0 (biên) |  |  |  |  |  |  |  | O |  |  |  |
|  |  |  | -1.000 (< 0) |  |  |  |  |  |  |  |  | O |  |  |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| Confirm | Return |  |  |  |  |  |  |  |  |  |  |  |  |  |
|  |  |  | 0 đ; Available (+1) |  | O |  |  |  |  |  |  |  |  |  |
|  |  |  | 15.000 đ (Overdue); Available (+1) |  |  | O |  |  |  |  |  |  |  |  |
|  |  |  | Price+20k (400k/140k/20k); Withdrawn (0) |  |  |  | O |  | O |  | O |  |  |  |
|  |  |  | Overdue + Đền bù (415k/130k); Withdrawn (0) |  |  |  |  | O |  | O |  |  |  |  |
|  | Exception |  |  |  |  |  |  |  |  |  |  |  |  |  |
|  |  |  | ArgumentOutOfRangeException |  |  |  |  |  |  |  |  | O |  |  |
| | | | | | | | | | | | | | | |
| Result | Type(N : Normal, A : Abnormal, B : Boundary) |  |  |  | N | N | N | N | N | N | B | A |  |  |
|  | Passed/Failed |  |  |  | P | P | P | P | P | P | P | P |  |  |
|  | Executed Date |  |  |  | 2026-12-16 | 2026-12-16 | 2026-12-16 | 2026-12-16 | 2026-12-16 | 2026-12-16 | 2026-12-16 | 2026-12-16 |  |  |
|  | Defect ID |  |  |  |  |  |  |  |  |  |  |  |  |  |

**Ghi chú trên ô:**
- `A5`: Not mandatory
- `C10`: Not mandatory

## RenewEval

| Function Code |  | RenewEval |  |  | Function Name |  |  |  |  |  | Evaluate |  |  |  |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| Created By |  | Group 17 |  |  | Executed By |  |  |  |  |  | Group 17 (NUnit 3.14.0) |  |  |  |
| Lines  of code |  | 37 |  |  | Lack of test cases |  |  |  |  |  | -4.3 |  |  |  |
| Test requirement |  | Kiểm thử quy tắc gia hạn phiếu mượn theo BR-03 (RenewalRules.Evaluate) |  |  |  |  |  |  |  |  |  |  |  |  |
| Passed |  | Failed |  |  | Untested |  |  |  |  |  | N/A/B |  |  | Total Test Cases |
| 8 |  | 0 |  |  | 0 |  |  |  |  |  | 1 | 4 | 3 | 8 |
| | | | | | | | | | | | | | | |
|  |  |  |  |  | UTCID01 | UTCID02 | UTCID03 | UTCID04 | UTCID05 | UTCID06 | UTCID07 | UTCID08 |  |  |
| Condition | Status |  |  |  |  |  |  |  |  |  |  |  |  |  |
|  |  |  | Borrowed |  | O | O |  | O |  | O | O | O |  |  |
|  |  |  | Returned |  |  |  | O |  |  |  |  |  |  |  |
|  |  |  | Overdue |  |  |  |  |  | O |  |  |  |  |  |
|  | RenewCount |  |  |  |  |  |  |  |  |  |  |  |  |  |
|  |  |  | 0 |  | O | O | O |  | O | O | O | O |  |  |
|  |  |  | 1 (>= MaxRenewals) |  |  |  |  | O |  |  |  |  |  |  |
|  | Thời điểm Now |  |  |  |  |  |  |  |  |  |  |  |  |  |
|  |  |  | Trước DueDate 2 ngày |  | O |  |  |  |  |  |  |  |  |  |
|  |  |  | Trước DueDate 1 ngày |  |  |  | O | O |  |  | O | O |  |  |
|  |  |  | Trong ngày DueDate (23:00 VN) |  |  | O |  |  |  |  |  |  |  |  |
|  |  |  | Ngày hôm sau 00:01 VN |  |  |  |  |  |  | O |  |  |  |  |
|  |  |  | Sau DueDate 1 ngày |  |  |  |  |  | O |  |  |  |  |  |
|  | UnpaidFines |  |  |  |  |  |  |  |  |  |  |  |  |  |
|  |  |  | False |  | O | O | O | O | O | O |  | O |  |  |
|  |  |  | True |  |  |  |  |  |  |  | O |  |  |  |
|  | ReservedByOthers |  |  |  |  |  |  |  |  |  |  |  |  |  |
|  |  |  | False |  | O | O | O | O | O | O | O |  |  |  |
|  |  |  | True |  |  |  |  |  |  |  |  | O |  |  |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| Confirm | Return |  |  |  |  |  |  |  |  |  |  |  |  |  |
|  |  |  | Ok (+7 ngày, RenewCount=1) |  | O | O |  |  |  |  |  |  |  |  |
|  |  |  | LOAN_ALREADY_RETURNED |  |  |  | O |  |  |  |  |  |  |  |
|  |  |  | RENEWAL_LIMIT_REACHED |  |  |  |  | O |  |  |  |  |  |  |
|  |  |  | LOAN_OVERDUE |  |  |  |  |  | O | O |  |  |  |  |
|  |  |  | READER_HAS_UNPAID_FINES |  |  |  |  |  |  |  | O |  |  |  |
|  |  |  | BOOK_RESERVED_BY_OTHERS |  |  |  |  |  |  |  |  | O |  |  |
| | | | | | | | | | | | | | | |
| Result | Type(N : Normal, A : Abnormal, B : Boundary) |  |  |  | N | B | A | B | A | B | A | A |  |  |
|  | Passed/Failed |  |  |  | P | P | P | P | P | P | P | P |  |  |
|  | Executed Date |  |  |  | 2026-12-16 | 2026-12-16 | 2026-12-16 | 2026-12-16 | 2026-12-16 | 2026-12-16 | 2026-12-16 | 2026-12-16 |  |  |
|  | Defect ID |  |  |  |  |  |  |  |  |  |  |  |  |  |

**Ghi chú trên ô:**
- `A5`: Not mandatory
- `C10`: Not mandatory

## GenBarcodes

| Function Code |  | GenBarcodes |  |  | Function Name |  |  |  |  |  | TryGenerate |  |  |  |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| Created By |  | Group 17 |  |  | Executed By |  |  |  |  |  | Group 17 (NUnit 3.14.0) |  |  |  |
| Lines  of code |  | 74 |  |  | Lack of test cases |  |  |  |  |  | -0.5999999999999996 |  |  |  |
| Test requirement |  | Kiểm thử sinh dãy mã vạch liên tiếp theo BR-19 (BarcodeSequence.TryGenerate) |  |  |  |  |  |  |  |  |  |  |  |  |
| Passed |  | Failed |  |  | Untested |  |  |  |  |  | N/A/B |  |  | Total Test Cases |
| 8 |  | 0 |  |  | 0 |  |  |  |  |  | 1 | 3 | 4 | 8 |
| | | | | | | | | | | | | | | |
|  |  |  |  |  | UTCID01 | UTCID02 | UTCID03 | UTCID04 | UTCID05 | UTCID06 | UTCID07 | UTCID08 |  |  |
| Condition | startBarcode |  |  |  |  |  |  |  |  |  |  |  |  |  |
|  |  |  | "LB-000123" |  | O |  |  |  |  |  |  |  |  |  |
|  |  |  | "  LB-B002-1  " |  |  | O |  |  |  |  |  |  |  |  |
|  |  |  | "LB-0001" |  |  |  | O |  |  |  |  |  |  |  |
|  |  |  | "LB-001" |  |  |  |  | O | O |  |  |  |  |  |
|  |  |  | "   " (rỗng) |  |  |  |  |  |  | O |  |  |  |  |
|  |  |  | "LB-ABC" (không có số) |  |  |  |  |  |  |  | O |  |  |  |
|  |  |  | "LB-99" |  |  |  |  |  |  |  |  | O |  |  |
|  | count |  |  |  |  |  |  |  |  |  |  |  |  |  |
|  |  |  | 3 |  | O |  |  |  |  |  |  |  |  |  |
|  |  |  | 1 (biên min) |  |  | O |  |  |  |  |  |  |  |  |
|  |  |  | 1000 (biên max) |  |  |  | O |  |  |  |  |  |  |  |
|  |  |  | 0 (< 1) |  |  |  |  | O |  |  |  |  |  |  |
|  |  |  | 1001 (> MaxCount) |  |  |  |  |  | O |  |  |  |  |  |
|  |  |  | 2 |  |  |  |  |  |  | O | O |  |  |  |
|  |  |  | 2 (cuối LB-100 = 6 ký tự) |  |  |  |  |  |  |  |  | O |  |  |
|  | maxLength |  |  |  |  |  |  |  |  |  |  |  |  |  |
|  |  |  | 50 |  | O | O | O | O | O | O | O |  |  |  |
|  |  |  | 5 |  |  |  |  |  |  |  |  | O |  |  |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| Confirm | Return |  |  |  |  |  |  |  |  |  |  |  |  |  |
|  |  |  | true (3 mã LB-000123..125) |  | O |  |  |  |  |  |  |  |  |  |
|  |  |  | true (1 mã LB-B002-1) |  |  | O |  |  |  |  |  |  |  |  |
|  |  |  | true (1000 mã tới LB-1000) |  |  |  | O |  |  |  |  |  |  |  |
|  |  |  | false (lỗi count ngoài 1..1000) |  |  |  |  | O | O |  |  |  |  |  |
|  |  |  | false (lỗi thiếu mã bắt đầu) |  |  |  |  |  |  | O |  |  |  |  |
|  |  |  | false (lỗi thiếu cụm chữ số) |  |  |  |  |  |  |  | O |  |  |  |
|  |  |  | false (vượt quá 5 ký tự) |  |  |  |  |  |  |  |  | O |  |  |
| Result | Type(N : Normal, A : Abnormal, B : Boundary) |  |  |  | N | B | B | A | B | A | A | B |  |  |
|  | Passed/Failed |  |  |  | P | P | P | P | P | P | P | P |  |  |
|  | Executed Date |  |  |  | 2026-12-16 | 2026-12-16 | 2026-12-16 | 2026-12-16 | 2026-12-16 | 2026-12-16 | 2026-12-16 | 2026-12-16 |  |  |
|  | Defect ID |  |  |  |  |  |  |  |  |  |  |  |  |  |

**Ghi chú trên ô:**
- `A5`: Not mandatory
- `C10`: Not mandatory

## EvalOtp

| Function Code |  | EvalOtp |  |  | Function Name |  |  |  |  |  | EvaluateAttempt |  |  |  |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| Created By |  | Group 17 |  |  | Executed By |  |  |  |  |  | Group 17 (NUnit 3.14.0) |  |  |  |
| Lines  of code |  | 109 |  |  | Lack of test cases |  |  |  |  |  | 3.9000000000000004 |  |  |  |
| Test requirement |  | Kiểm thử xác thực và giới hạn số lần nhập sai OTP theo BR-31 (PasswordResetRules.EvaluateAttempt) |  |  |  |  |  |  |  |  |  |  |  |  |
| Passed |  | Failed |  |  | Untested |  |  |  |  |  | N/A/B |  |  | Total Test Cases |
| 7 |  | 0 |  |  | 0 |  |  |  |  |  | 1 | 3 | 3 | 7 |
| | | | | | | | | | | | | | | |
|  |  |  |  |  | UTCID01 | UTCID02 | UTCID03 | UTCID04 | UTCID05 | UTCID06 | UTCID07 |  |  |  |
| Condition | otp |  |  |  |  |  |  |  |  |  |  |  |  |  |
|  |  |  | Hợp lệ (Attempts=0, chưa dùng) |  | O | O |  |  | O |  |  |  |  |  |
|  |  |  | Attempts = 3 (sai lần 4) |  |  |  | O |  |  |  |  |  |  |  |
|  |  |  | Attempts = 4 (sai lần 5) |  |  |  |  | O |  |  |  |  |  |  |
|  |  |  | Đã ConsumedAt != null |  |  |  |  |  |  | O |  |  |  |  |
|  |  |  | null |  |  |  |  |  |  |  | O |  |  |  |
|  | candidateOtp |  |  |  |  |  |  |  |  |  |  |  |  |  |
|  |  |  | Đúng mã "482910" |  | O |  |  |  | O | O | O |  |  |  |
|  |  |  | Sai mã "000000" |  |  | O | O | O |  |  |  |  |  |  |
|  | now |  |  |  |  |  |  |  |  |  |  |  |  |  |
|  |  |  | BaseNow + 2 phút |  | O |  |  |  |  | O |  |  |  |  |
|  |  |  | BaseNow + 1 phút |  |  | O | O | O |  |  |  |  |  |  |
|  |  |  | Đúng mốc ExpiresAt (+5 phút) |  |  |  |  |  | O |  |  |  |  |  |
|  |  |  | BaseNow |  |  |  |  |  |  |  | O |  |  |  |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| Confirm | Return |  |  |  |  |  |  |  |  |  |  |  |  |  |
|  |  |  | Valid (ConsumedAt=null) |  | O |  |  |  |  |  |  |  |  |  |
|  |  |  | WrongOtp (Attempts=1) |  |  | O |  |  |  |  |  |  |  |  |
|  |  |  | WrongOtp (Attempts=4) |  |  |  | O |  |  |  |  |  |  |  |
|  |  |  | InvalidatedByAttempts (ConsumedAt=now) |  |  |  |  | O |  |  |  |  |  |  |
|  |  |  | ExpiredOrConsumed |  |  |  |  |  | O | O |  |  |  |  |
|  | Exception |  |  |  |  |  |  |  |  |  |  |  |  |  |
|  |  |  | ArgumentNullException |  |  |  |  |  |  |  | O |  |  |  |
| Result | Type(N : Normal, A : Abnormal, B : Boundary) |  |  |  | N | A | B | B | B | A | A |  |  |  |
|  | Passed/Failed |  |  |  | P | P | P | P | P | P | P |  |  |  |
|  | Executed Date |  |  |  | 2026-12-16 | 2026-12-16 | 2026-12-16 | 2026-12-16 | 2026-12-16 | 2026-12-16 | 2026-12-16 |  |  |  |
|  | Defect ID |  |  |  |  |  |  |  |  |  |  |  |  |  |

**Ghi chú trên ô:**
- `A5`: Not mandatory
- `C10`: Not mandatory

## IsValidEmail

| Function Code |  | IsValidEmail |  |  | Function Name |  |  |  |  |  | IsValidEmail |  |  |  |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| Created By |  | Group 17 |  |  | Executed By |  |  |  |  |  | Group 17 (NUnit 3.14.0) |  |  |  |
| Lines  of code |  | 19 |  |  | Lack of test cases |  |  |  |  |  | -4.1 |  |  |  |
| Test requirement |  | Kiểm thử validate email phía client theo BR-26 và ValidationLimits.EmailMaxLength (FormValidation.IsValidEmail) |  |  |  |  |  |  |  |  |  |  |  |  |
| Passed |  | Failed |  |  | Untested |  |  |  |  |  | N/A/B |  |  | Total Test Cases |
| 6 |  | 0 |  |  | 0 |  |  |  |  |  | 2 | 3 | 1 | 6 |
| | | | | | | | | | | | | | | |
|  |  |  |  |  | UTCID01 | UTCID02 | UTCID03 | UTCID04 | UTCID05 | UTCID06 |  |  |  |  |
| Condition | value |  |  |  |  |  |  |  |  |  |  |  |  |  |
|  |  |  | "user@gmail.com" |  | O |  |  |  |  |  |  |  |  |  |
|  |  |  | "  reader@lib.vn  " |  |  | O |  |  |  |  |  |  |  |  |
|  |  |  | null / "   " |  |  |  | O |  |  |  |  |  |  |  |
|  |  |  | "invalid-email.vn" |  |  |  |  | O |  |  |  |  |  |  |
|  |  |  | "reader@lib..vn" (2 dấu chấm liên tiếp) |  |  |  |  |  | O |  |  |  |  |  |
|  |  |  | 101 ký tự (> EmailMaxLength=100) |  |  |  |  |  |  | O |  |  |  |  |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| Confirm | Return |  |  |  |  |  |  |  |  |  |  |  |  |  |
|  |  |  | true |  | O | O |  |  |  |  |  |  |  |  |
|  |  |  | false |  |  |  | O | O | O | O |  |  |  |  |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| Result | Type(N : Normal, A : Abnormal, B : Boundary) |  |  |  | N | N | A | A | A | B |  |  |  |  |
|  | Passed/Failed |  |  |  | P | P | P | P | P | P |  |  |  |  |
|  | Executed Date |  |  |  | 2026-12-16 | 2026-12-16 | 2026-12-16 | 2026-12-16 | 2026-12-29 | 2026-12-29 |  |  |  |  |
|  | Defect ID |  |  |  |  |  |  |  | DFID001 | DFID002 |  |  |  |  |

**Ghi chú trên ô:**
- `A5`: Not mandatory
- `C10`: Not mandatory

## IsValidPhone

| Function Code |  | IsValidPhone |  |  | Function Name |  |  |  |  |  | IsValidPhone |  |  |  |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| Created By |  | Group 17 |  |  | Executed By |  |  |  |  |  | Group 17 (NUnit 3.14.0) |  |  |  |
| Lines  of code |  | 19 |  |  | Lack of test cases |  |  |  |  |  | -4.1 |  |  |  |
| Test requirement |  | Kiểm thử validate số điện thoại phía client đồng bộ với ProfileRules.PhonePattern (FormValidation.IsValidPhone) |  |  |  |  |  |  |  |  |  |  |  |  |
| Passed |  | Failed |  |  | Untested |  |  |  |  |  | N/A/B |  |  | Total Test Cases |
| 6 |  | 0 |  |  | 0 |  |  |  |  |  | 2 | 1 | 3 | 6 |
| | | | | | | | | | | | | | | |
|  |  |  |  |  | UTCID01 | UTCID02 | UTCID03 | UTCID04 | UTCID05 | UTCID06 |  |  |  |  |
| Condition | value |  |  |  |  |  |  |  |  |  |  |  |  |  |
|  |  |  | "0912345678" (10 số) |  | O |  |  |  |  |  |  |  |  |  |
|  |  |  | "091234567" (9 số - biên min) |  |  | O |  |  |  |  |  |  |  |  |
|  |  |  | "0912 345 678" (có khoảng trắng) |  |  |  | O |  |  |  |  |  |  |  |
|  |  |  | "09123456" (8 số < min) |  |  |  |  | O |  |  |  |  |  |  |
|  |  |  | "0912345678901" (13 số <= 15) |  |  |  |  |  | O |  |  |  |  |  |
|  |  |  | "+84912345678" (có dấu '+') |  |  |  |  |  |  | O |  |  |  |  |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| Confirm | Return |  |  |  |  |  |  |  |  |  |  |  |  |  |
|  |  |  | true |  | O | O | O |  | O |  |  |  |  |  |
|  |  |  | false |  |  |  |  | O |  | O |  |  |  |  |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| Result | Type(N : Normal, A : Abnormal, B : Boundary) |  |  |  | N | B | N | B | B | A |  |  |  |  |
|  | Passed/Failed |  |  |  | P | P | P | P | P | P |  |  |  |  |
|  | Executed Date |  |  |  | 2026-12-16 | 2026-12-16 | 2026-12-16 | 2026-12-16 | 2026-12-29 | 2026-12-29 |  |  |  |  |
|  | Defect ID |  |  |  |  |  |  |  | DFID003 | DFID004 |  |  |  |  |

**Ghi chú trên ô:**
- `A5`: Not mandatory
- `C10`: Not mandatory

## RememberedLogin

| Function Code |  | RememberedLogin |  |  | Function Name |  |  |  |  |  | Load / Save / Clear |  |  |  |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| Created By |  | Group 17 |  |  | Executed By |  |  |  |  |  | Group 17 (NUnit 3.14.0) |  |  |  |
| Lines  of code |  | 84 |  |  | Lack of test cases |  |  |  |  |  | 2.4000000000000004 |  |  |  |
| Test requirement |  | Kiểm thử lưu/đọc/xóa tên đăng nhập an toàn (FileRememberedLoginStore - FR-AUTH-04, PR #57) |  |  |  |  |  |  |  |  |  |  |  |  |
| Passed |  | Failed |  |  | Untested |  |  |  |  |  | N/A/B |  |  | Total Test Cases |
| 6 |  | 0 |  |  | 0 |  |  |  |  |  | 3 | 2 | 1 | 6 |
| | | | | | | | | | | | | | | |
|  |  |  |  |  | UTCID01 | UTCID02 | UTCID03 | UTCID04 | UTCID05 | UTCID06 |  |  |  |  |
| Condition | value |  |  |  |  |  |  |  |  |  |  |  |  |  |
|  | Đầu vào Save/File |  | "22520001" | Lưu mã thẻ hợp lệ rồi Load | O |  |  |  |  |  |  |  |  |  |
|  | Đầu vào Save/File |  | "  user@gmail.com  " | Có khoảng trắng hai đầu |  | O |  |  |  |  |  |  |  |  |
|  | Đầu vào Save/File |  | Missing file | File lưu chưa tồn tại |  |  | O |  |  |  |  |  |  |  |
|  | Đầu vào Save/File |  | "{broken-json" | Nội dung JSON bị hỏng |  |  |  | O |  |  |  |  |  |  |
|  | Đầu vào Save/File |  | "   " | Chuỗi rỗng / chỉ khoảng trắng |  |  |  |  | O |  |  |  |  |  |
|  | Thao tác Clear |  | Save -> Clear() | Xóa tên đăng nhập đã lưu |  |  |  |  |  | O |  |  |  |  |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
|  | Xác nhận (Confirm) |  |  |  |  |  |  |  |  |  |  |  |  |  |
|  | Return / File |  | UserName only | Trả tên đã trim; JSON không chứa password/token | O | O |  |  |  |  |  |  |  |  |
|  | Return / File |  | null (no crash) | Load trả null an toàn, không ném ngoại lệ |  |  | O | O |  |  |  |  |  |  |
|  | Return / File |  | File deleted / null | File bị xóa và Load trả null |  |  |  |  | O | O |  |  |  |  |
| | | | | | | | | | | | | | | |
| Confirm |  |  |  |  |  |  |  |  |  |  |  |  |  |  |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| Result | Type(N : Normal, A : Abnormal, B : Boundary) |  |  |  | N | N | A | A | B | N |  |  |  |  |
|  | Passed/Failed |  |  |  | P | P | P | P | P | P |  |  |  |  |
|  | Executed Date |  |  |  | 21/12/2026 | 21/12/2026 | 21/12/2026 | 21/12/2026 | 21/12/2026 | 21/12/2026 |  |  |  |  |
|  | Defect ID |  |  |  |  |  |  |  |  |  |  |  |  |  |

**Ghi chú trên ô:**
- `A5`: Not mandatory
- `C10`: Not mandatory

## Test Report

| UNIT TEST REPORT |  |  |  |  |  |  |  |  |
|---|---|---|---|---|---|---|---|---|
| | | | | | | | | |
| Project Name | LIBERO – Online Library Management System (LMS) |  | Creator |  | Group 17 |  |  |  |
| Project Code | LIBERO-LMS |  | Reviewer/Approver |  | ThS. Nguyễn Thị Thanh Trúc |  |  |  |
| Document Code | LIBERO-LMS_Unit Test Report_v1.0 |  | Issue Date |  | 21/12/2026 |  |  |  |
| Notes | LIBERO Unit Test Automation (NUnit 3.14.0): 10 functions (72 test cases across Domain, Accounts, and WPF Auth/Helpers) |  |  |  |  |  |  |  |
| | | | | | | | | |
| | | | | | | | | |
| | | | | | | | | |
| No | Function code | Passed | Failed | Untested | N | A | B | Total Test Cases |
| 1 | GetStatus | 7 | 0 | 0 | 2 | 1 | 4 | 7 |
| 2 | BorrowCheck | 9 | 0 | 0 | 1 | 5 | 3 | 9 |
| 3 | OverdueDays | 7 | 0 | 0 | 4 | 1 | 2 | 7 |
| 4 | SettleReturn | 8 | 0 | 0 | 6 | 1 | 1 | 8 |
| 5 | RenewEval | 8 | 0 | 0 | 1 | 4 | 3 | 8 |
| 6 | GenBarcodes | 8 | 0 | 0 | 1 | 3 | 4 | 8 |
| 7 | EvalOtp | 7 | 0 | 0 | 1 | 3 | 3 | 7 |
| 8 | IsValidEmail | 6 | 0 | 0 | 2 | 3 | 1 | 6 |
| 9 | IsValidPhone | 6 | 0 | 0 | 2 | 1 | 3 | 6 |
| 10 | RememberedLogin | 6 | 0 | 0 | 3 | 2 | 1 | 6 |
|  | Sub total | 72 | 0 | 0 | 23 | 24 | 25 | 72 |
| | | | | | | | | |
|  | Test coverage |  | 100 | % |  |  |  |  |
|  | Test successful coverage |  | 100 | % |  |  |  |  |
|  | Normal case |  | 31.944444444444443 | % |  |  |  |  |
|  | Abnormal case |  | 33.333333333333336 | % |  |  |  |  |
|  | Boundary case |  | 34.72222222222222 | % |  |  |  |  |
