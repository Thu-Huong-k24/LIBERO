# Lab 2 – Unit Test Cases

Nguồn: `740e9ef3-Lab2.xlsx` — 14 sheet, được chuyển từ Excel sang Markdown.

Ghi chú: hình ảnh nhúng trong workbook không được đưa vào file này.

## Mục lục
- [Guidleline](#guidleline)
- [Cover](#cover)
- [FunctionList](#functionlist)
- [Test Report](#test-report)
- [BookAvailability](#bookavailability)
- [OverdueDays](#overduedays)
- [LateFine](#latefine)
- [SettleReturn](#settlereturn)
- [BorrowCheck](#borrowcheck)
- [RenewalEval](#renewaleval)
- [BarcodeGen](#barcodegen)
- [CopyState](#copystate)
- [ReserveState](#reservestate)
- [ReportPeriod](#reportperiod)

## Guidleline

| Guideline to make and understand Unit Test Case |
|---|
| |
| 1. Overview |
| - In the template, Unit test cases are based on functions. Each sheet presents test cases for one function. |
| - Cover: General information of the project and Unit Test cases |
| - FunctionList: The list of Classes and Functions in the document. <br>     + To control that the number of Unit TC meets customer's requirement or the norm, user should fill value for  <br>     'Normal number of Test cases/KLOC'. |
| + Click on Function link to open the related Test cases of the function.  <br>     Note: You should create new Function sheet before creating the link |
| - Test Report: provide the overview results of Functions Unit test: Test coverage, Test successful coverage <br>    (Summary, for normal/abnormal/boundary cases) |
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
| - Function Name: it is name of the function and updated automatically according to FunctionList sheet. |
| - Created By: Name of creator. |
| - Executed By: Name of person who executes the unit test |
| - Lines of code: Number of Code line of the function. |
| - Test requirement: Brief description about requirements which are tested in this function, it is not mandatory. |

## Cover

|  | UNIT TEST CASE |  |  |  |  |
|---|---|---|---|---|---|
| | | | | | |
| Project Name | LIBERO – Hệ thống quản lý thư viện trực tuyến |  |  | Creator | Group 17 |
| Project Code | LIBERO-LMS |  |  | Reviewer/Approver | ThS. Nguyễn Thị Thanh Trúc |
| Document Code | LIBERO-LMS_UTC_v2.0 |  |  | Issue Date | 18/12/2026 |
|  |  |  |  | Version | 2.0 |
| | | | | | |
| | | | | | |
| Record of change |  |  |  |  |  |
| Effective Date | Version | Change Item | *A,D,M | Change description | Reference |
| 13/10/2026 | 1.0 | All | A | Xây dựng bộ Unit Test Case mẫu (DateTimeChecker: DaysInMonth, CheckDate) | Lab 2 Template |
| 18/12/2026 | 2.0 | All | A, M | Xây dựng bộ Unit Test Case cho 10 hàm nghiệp vụ lõi tầng Domain của dự án LIBERO (94 UTCID), kiểm chứng thật qua LIBERO.Api.Tests.Domain | src/LIBERO.Api/Domain/*.cs, tests/LIBERO.Api.Tests/Domain/*.cs |

## FunctionList

|  |  |  |  | UNIT TEST CASE LIST |  |  |  |
|---|---|---|---|---|---|---|---|
| | | | | | | | |
| Project Name |  |  |  | LIBERO – Hệ thống quản lý thư viện trực tuyến |  |  |  |
| Project Code |  |  |  | LIBERO-LMS |  |  |  |
| Normal number of Test cases/KLOC |  |  |  | 100.0 |  |  |  |
| Test Environment Setup Description |  |  |  | Windows 10/11, .NET 10 (LIBERO.Api), LIBERO.Contracts v2.2.0, xUnit (LIBERO.Api.Tests) |  |  |  |
| | | | | | | | |
| | | | | | | | |
| No | Requirement <br> Name | Class Name | Function Name | Function Code(Optional) | Sheet Name | Description | Pre-Condition |
| 1.0 | Phân loại trạng thái khả dụng của đầu sách (BR-08) | BookAvailabilityRules | GetStatus | BookAvailability | BookAvailability | Xác định trạng thái Available (>3), Limited (1..3) hoặc Unavailable (<=0) theo số bản sao khả dụng | Không phụ thuộc DB; quy tắc BR-08 (BookAvailabilityRulesTests) |
| 2.0 | Tính số ngày lịch quá hạn theo giờ Việt Nam (BR-05, AC-08) | LoanRules | OverdueDays | OverdueDays | OverdueDays | Tính max(0, ngày(trả) - ngày(DueDate)) theo ngày lịch UTC+7, trả trong ngày DueDate = 0 | VietnamCalendar.ToLocalDate (UTC+7); quy tắc BR-05, BR-17, D-05, AC-08 |
| 3.0 | Tính tiền phạt quá hạn theo ngày trễ và đơn giá (BR-05) | LoanRules | LateFine | LateFine | LateFine | Tính tiền phạt quá hạn = overdueDays * fineRate; chặn tham số âm bằng ArgumentOutOfRangeException | overdueDays >= 0 và fineRate >= 0 (BR-05, FineRulesTests) |
| 4.0 | Tính phạt tổng hợp và chuyển trạng thái bản sao khi trả sách (UC-11) | FineRules | SettleReturn | SettleReturn | SettleReturn | Tính tổng phạt quá hạn (BR-05) + đền bù (BR-06: giá + 20.000₫) và đổi trạng thái bản sao (BR-09, BR-18) | CopyStateMachine (Borrowed -> Available/Withdrawn), LoanRules.OverdueDays |
| 5.0 | Kiểm tra điều kiện mượn sách tại quầy theo thứ tự ưu tiên (BR-07, D-04) | BorrowEligibility | Check | BorrowCheck | BorrowCheck | Kiểm theo thứ tự cố định: Khóa -> Nợ phạt -> Quá hạn -> Hạn mức MaxBooks (D-04, AC-03) | BusinessParameters mặc định MaxBooks = 5; BorrowEligibilityTests |
| 6.0 | Đánh giá điều kiện gia hạn phiếu mượn (+7 ngày) (BR-03) | RenewalRules | Evaluate | RenewalEval | RenewalEval | Kiểm tra đủ 4 điều kiện gia hạn (RenewCount < 1, chưa quá hạn UTC+7, không nợ phạt, không có người giữ) và cộng +7 ngày | LoanRules.IsOverdue (UTC+7); MaxRenewals = 1, RenewDays = 7 (RenewalRulesTests) |
| 7.0 | Sinh dãy mã vạch liên tiếp cho bản sao mới (BR-19, D-25) | BarcodeSequence | TryGenerate | BarcodeGen | BarcodeGen | Tăng cụm chữ số cuối (giữ zero-padding, hỗ trợ hậu tố và BigInteger), chặn count > 1000 hoặc vượt maxLength | MaxCount = 1000 (D-36); Regex TrailingDigitsPattern (BarcodeSequenceTests) |
| 8.0 | Máy trạng thái bản sao vật lý và delta tồn kho (BR-09, BR-13, BR-18) | CopyStateMachine | Apply | CopyState | CopyState | Kiểm soát 6 chuyển trạng thái hợp lệ của bản sao (Available/Reserved/Borrowed/Withdrawn) và mã lỗi xung đột 409 | CONTRACT_MAPPING §5; StateMachineTests |
| 9.0 | Máy trạng thái đơn đặt giữ sách (BR-13, BR-14) | ReservationStateMachine | Apply | ReserveState | ReserveState | Kiểm soát vòng đời đơn đặt giữ (Pending/Confirmed -> Rejected/Cancelled/Expired/Completed) và chặn trạng thái cuối | CONTRACT_MAPPING §5; StateMachineTests |
| 10.0 | Tính cửa sổ kỳ báo cáo và kỳ đối chiếu liền trước (UC-14, D-14) | ReportPeriodRules | Resolve | ReportPeriod | ReportPeriod | Quy đổi Last3Months / Last6Months / ThisYear sang danh sách MonthSlot theo UTC+7 và cửa sổ kỳ liền trước cùng độ dài | VietnamCalendar (UTC+7); ReportPeriodRulesTests |

## Test Report

| UNIT TEST REPORT |  |  |  |  |  |  |  |  |
|---|---|---|---|---|---|---|---|---|
| | | | | | | | | |
| Project Name | LIBERO – Hệ thống quản lý thư viện trực tuyến |  | Creator |  | Group 17 |  |  |  |
| Project Code | LIBERO-LMS |  | Reviewer/Approver |  | ThS. Nguyễn Thị Thanh Trúc |  |  |  |
| Document Code | LIBERO-LMS_Test Report_v2.0 |  | Issue Date |  | 18/12/2026 |  |  |  |
| Notes | Bộ Unit Test Case v2.0 bao phủ 10 hàm nghiệp vụ lõi tầng Domain (LIBERO.Api/Domain); đã chạy kiểm chứng xUnit LIBERO.Api.Tests.Domain ngày 29/12/2026 (189/189 pass, 0 fail). |  |  |  |  |  |  |  |
| | | | | | | | | |
| | | | | | | | | |
| | | | | | | | | |
| No | Function code | Passed | Failed | Untested | N | A | B | Total Test Cases |
| 1.0 | BookAvailability | 8 | 0 | 0 | 2 | 1 | 5 | 8 |
| 2.0 | OverdueDays | 8 | 0 | 0 | 2 | 1 | 5 | 8 |
| 3.0 | LateFine | 8 | 0 | 0 | 3 | 2 | 3 | 8 |
| 4.0 | SettleReturn | 10 | 0 | 0 | 6 | 3 | 1 | 10 |
| 5.0 | BorrowCheck | 10 | 0 | 0 | 2 | 5 | 3 | 10 |
| 6.0 | RenewalEval | 10 | 0 | 0 | 1 | 7 | 2 | 10 |
| 7.0 | BarcodeGen | 12 | 0 | 0 | 4 | 4 | 4 | 12 |
| 8.0 | CopyState | 10 | 0 | 0 | 6 | 4 | 0 | 10 |
| 9.0 | ReserveState | 10 | 0 | 0 | 7 | 3 | 0 | 10 |
| 10.0 | ReportPeriod | 8 | 0 | 0 | 3 | 1 | 4 | 8 |
|  | Sub total | 94 | 0 | 0 | 36 | 31 | 27 | 94 |
| | | | | | | | | |
|  | Test coverage |  | 100 | % |  |  |  |  |
|  | Test successful coverage |  | 100 | % |  |  |  |  |
|  | Normal case |  | 38.29787234 | % |  |  |  |  |
|  | Abnormal case |  | 32.9787234 | % |  |  |  |  |
|  | Boundary case |  | 28.72340426 | % |  |  |  |  |

## BookAvailability

| Function Code |  | BookAvailability |  |  | Function Name |  |  |  |  |  | GetStatus(int availableCopies) : BookAvailabilityStatus |  |  |  |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| Created By |  | Group 17 |  |  | Executed By |  |  |  |  |  | Group 17 |  |  |  |
| Lines of code |  | 17.0 |  |  | Lack of test cases |  |  |  |  |  | -6.3 |  |  |  |
| Test requirement |  | Kiểm tra phân loại trạng thái đầu sách theo số bản khả dụng N (FR-CAT-05, BR-08) |  |  |  |  |  |  |  |  |  |  |  |  |
| Passed |  | Failed |  |  | Untested |  |  |  |  |  | N/A/B |  |  | Total Test Cases |
| 8 |  | 0 |  |  | 0 |  |  |  |  |  | 2 | 1 | 5 | 8 |
| | | | | | | | | | | | | | | |
|  |  |  |  |  | UTCID01 | UTCID02 | UTCID03 | UTCID04 | UTCID05 | UTCID06 | UTCID07 | UTCID08 |  |  |
| Condition | Điều kiện (Condition) |  |  |  |  |  |  |  |  |  |  |  |  |  |
|  | Số bản khả dụng (availableCopies) |  | -1.0 | Số âm bất thường (< 0) | O |  |  |  |  |  |  |  |  |  |
|  | Số bản khả dụng (availableCopies) |  | 0.0 | Biên 0 bản (Hết sách) |  | O |  |  |  |  |  |  |  |  |
|  | Số bản khả dụng (availableCopies) |  | 1.0 | Biên dưới Limited (1 bản) |  |  | O |  |  |  |  |  |  |  |
|  | Số bản khả dụng (availableCopies) |  | 2.0 | Giá trị giữa khoảng Limited (2 bản) |  |  |  | O |  |  |  |  |  |  |
|  | Số bản khả dụng (availableCopies) |  | 3.0 | Biên trên Limited (3 bản) |  |  |  |  | O |  |  |  |  |  |
|  | Số bản khả dụng (availableCopies) |  | 4.0 | Biên dưới Available (4 bản) |  |  |  |  |  | O |  |  |  |  |
|  | Số bản khả dụng (availableCopies) |  | 10.0 | Số lượng bình thường (> 3) |  |  |  |  |  |  | O |  |  |  |
|  | Số bản khả dụng (availableCopies) |  | 2147483647.0 | Biên trên int.MaxValue |  |  |  |  |  |  |  | O |  |  |
| | | | | | | | | | | | | | | |
| Confirm | Xác nhận (Confirm) |  |  |  |  |  |  |  |  |  |  |  |  |  |
|  | Giá trị trả về (Return) |  | Unavailable | Trả về BookAvailabilityStatus.Unavailable (N <= 0) | O | O |  |  |  |  |  |  |  |  |
|  | Giá trị trả về (Return) |  | Limited | Trả về BookAvailabilityStatus.Limited (1 <= N <= 3) |  |  | O | O | O |  |  |  |  |  |
|  | Giá trị trả về (Return) |  | Available | Trả về BookAvailabilityStatus.Available (N > 3) |  |  |  |  |  | O | O | O |  |  |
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
| | | | | | | | | | | | | | | |
| Result | Loại (N: Normal, B: Boundary, A: Abnormal) |  |  |  | A | B | B | N | B | B | N | B |  |  |
|  | Kết quả (P: Pass, F: Fail) |  |  |  | P | P | P | P | P | P | P | P |  |  |
|  | Ngày thực hiện |  |  |  | 18/12/2026 | 18/12/2026 | 18/12/2026 | 18/12/2026 | 18/12/2026 | 18/12/2026 | 18/12/2026 | 18/12/2026 |  |  |
|  | Defect ID |  |  |  |  |  |  |  |  |  |  |  |  |  |

## OverdueDays

| Function Code |  | OverdueDays |  |  | Function Name |  |  |  |  |  | OverdueDays(DateTimeOffset dueDate, DateTimeOffset returnedAt) : int |  |  |  |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| Created By |  | Group 17 |  |  | Executed By |  |  |  |  |  | Group 17 |  |  |  |
| Lines of code |  | 18.0 |  |  | Lack of test cases |  |  |  |  |  | -6.2 |  |  |  |
| Test requirement |  | Kiểm tra số ngày trễ theo ngày lịch Việt Nam UTC+7 (BR-05, D-05, D-19, AC-08) |  |  |  |  |  |  |  |  |  |  |  |  |
| Passed |  | Failed |  |  | Untested |  |  |  |  |  | N/A/B |  |  | Total Test Cases |
| 8 |  | 0 |  |  | 0 |  |  |  |  |  | 2 | 1 | 5 | 8 |
| | | | | | | | | | | | | | | |
|  |  |  |  |  | UTCID01 | UTCID02 | UTCID03 | UTCID04 | UTCID05 | UTCID06 | UTCID07 | UTCID08 |  |  |
| Condition | Điều kiện (Condition) |  |  |  |  |  |  |  |  |  |  |  |  |  |
|  | Mốc trả so với DueDate (UTC+7) |  | DueDate - 2d | Trả sớm trước hạn 2 ngày | O |  |  |  |  |  |  |  |  |  |
|  | Mốc trả so với DueDate (UTC+7) |  | DueDate (exact) | Trả đúng thời điểm DueDate |  | O |  |  |  |  |  |  |  |  |
|  | Mốc trả so với DueDate (UTC+7) |  | Same VN day (23:59) | Trễ giờ nhưng cùng ngày lịch DueDate (16:59 UTC = 23:59 VN) |  |  | O |  |  |  |  |  |  |  |
|  | Mốc trả so với DueDate (UTC+7) |  | Next VN day (+1m) | Vừa sang 00:00 ngày hôm sau (17:00 UTC = 00:00 VN) |  |  |  | O |  |  |  |  |  |  |
|  | Mốc trả so với DueDate (UTC+7) |  | DueDate + 1d | Trả trễ đúng 1 ngày lịch (AC-08) |  |  |  |  | O |  |  |  |  |  |
|  | Mốc trả so với DueDate (UTC+7) |  | DueDate + 3d | Trả trễ 3 ngày lịch (M3-09) |  |  |  |  |  | O |  |  |  |  |
|  | Mốc trả so với DueDate (UTC+7) |  | DueDate + 30d | Trả trễ 30 ngày lịch |  |  |  |  |  |  | O |  |  |  |
|  | Mốc trả so với DueDate (UTC+7) |  | UTC vs +07:00 | Cùng instant nhưng offset khác nhau (+00:00 vs +07:00) |  |  |  |  |  |  |  | O |  |  |
| | | | | | | | | | | | | | | |
| Confirm | Xác nhận (Confirm) |  |  |  |  |  |  |  |  |  |  |  |  |  |
|  | Giá trị trả về (Return OverdueDays) |  | 0.0 | Trả về 0 ngày (không âm, đúng ngày DueDate không phạt) | O | O | O |  |  |  |  | O |  |  |
|  | Giá trị trả về (Return OverdueDays) |  | 1.0 | Trả về 1 ngày trễ |  |  |  | O | O |  |  |  |  |  |
|  | Giá trị trả về (Return OverdueDays) |  | 3.0 | Trả về 3 ngày trễ |  |  |  |  |  | O |  |  |  |  |
|  | Giá trị trả về (Return OverdueDays) |  | 30.0 | Trả về 30 ngày trễ |  |  |  |  |  |  | O |  |  |  |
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
| Result | Loại (N: Normal, B: Boundary, A: Abnormal) |  |  |  | A | B | B | B | B | N | N | B |  |  |
|  | Kết quả (P: Pass, F: Fail) |  |  |  | P | P | P | P | P | P | P | P |  |  |
|  | Ngày thực hiện |  |  |  | 18/12/2026 | 18/12/2026 | 18/12/2026 | 18/12/2026 | 18/12/2026 | 18/12/2026 | 18/12/2026 | 18/12/2026 |  |  |
|  | Defect ID |  |  |  |  |  |  |  |  |  |  |  |  |  |

## LateFine

| Function Code |  | LateFine |  |  | Function Name |  |  |  |  |  | LateFine(int overdueDays, decimal fineRate) : decimal |  |  |  |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| Created By |  | Group 17 |  |  | Executed By |  |  |  |  |  | Group 17 |  |  |  |
| Lines of code |  | 24.0 |  |  | Lack of test cases |  |  |  |  |  | -5.6 |  |  |  |
| Test requirement |  | Kiểm tra công thức tính phạt quá hạn và kiểm tra tham số âm (BR-05) |  |  |  |  |  |  |  |  |  |  |  |  |
| Passed |  | Failed |  |  | Untested |  |  |  |  |  | N/A/B |  |  | Total Test Cases |
| 8 |  | 0 |  |  | 0 |  |  |  |  |  | 3 | 2 | 3 | 8 |
| | | | | | | | | | | | | | | |
|  |  |  |  |  | UTCID01 | UTCID02 | UTCID03 | UTCID04 | UTCID05 | UTCID06 | UTCID07 | UTCID08 |  |  |
| Condition | Điều kiện (Condition) |  |  |  |  |  |  |  |  |  |  |  |  |  |
|  | Số ngày trễ (overdueDays) |  | -1.0 | Số ngày âm bất thường (< 0) |  |  |  |  |  |  | O |  |  |  |
|  | Số ngày trễ (overdueDays) |  | 0.0 | Biên 0 ngày (đúng hạn) | O |  |  |  |  |  |  |  |  |  |
|  | Số ngày trễ (overdueDays) |  | 1.0 | Biên 1 ngày trễ |  | O |  |  |  |  |  |  |  |  |
|  | Số ngày trễ (overdueDays) |  | 3.0 | Bình thường 3 ngày (M3-09) |  |  | O |  |  | O |  |  |  |  |
|  | Số ngày trễ (overdueDays) |  | 14.0 | Bình thường 14 ngày |  |  |  | O | O |  |  |  |  |  |
|  | Số ngày trễ (overdueDays) |  | 5.0 | Dùng với đơn giá âm |  |  |  |  |  |  |  | O |  |  |
| | | | | | | | | | | | | | | |
|  | Đơn giá phạt/ngày (fineRate) |  | -1000.0 | Đơn giá âm bất thường (< 0) |  |  |  |  |  |  |  | O |  |  |
|  | Đơn giá phạt/ngày (fineRate) |  | 0.0 | Biên đơn giá = 0 ₫ |  |  |  |  |  | O |  |  |  |  |
|  | Đơn giá phạt/ngày (fineRate) |  | 5000.0 | Đơn giá mặc định 5.000 ₫/ngày | O | O | O | O |  |  | O |  |  |  |
|  | Đơn giá phạt/ngày (fineRate) |  | 10000.0 | Đơn giá cấu hình 10.000 ₫/ngày |  |  |  |  | O |  |  |  |  |  |
| | | | | | | | | | | | | | | |
| Confirm | Xác nhận (Confirm) |  |  |  |  |  |  |  |  |  |  |  |  |  |
|  | Giá trị trả về / Ngoại lệ |  | 0.0 | Trả về 0 ₫ | O |  |  |  |  | O |  |  |  |  |
|  | Giá trị trả về / Ngoại lệ |  | 5000.0 | Trả về 5.000 ₫ |  | O |  |  |  |  |  |  |  |  |
|  | Giá trị trả về / Ngoại lệ |  | 15000.0 | Trả về 15.000 ₫ |  |  | O |  |  |  |  |  |  |  |
|  | Giá trị trả về / Ngoại lệ |  | 70000.0 | Trả về 70.000 ₫ |  |  |  | O |  |  |  |  |  |  |
|  | Giá trị trả về / Ngoại lệ |  | 140000.0 | Trả về 140.000 ₫ |  |  |  |  | O |  |  |  |  |  |
|  | Giá trị trả về / Ngoại lệ |  | Exception | Ném ArgumentOutOfRangeException |  |  |  |  |  |  | O | O |  |  |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| Result | Loại (N: Normal, B: Boundary, A: Abnormal) |  |  |  | B | B | N | N | N | B | A | A |  |  |
|  | Kết quả (P: Pass, F: Fail) |  |  |  | P | P | P | P | P | P | P | P |  |  |
|  | Ngày thực hiện |  |  |  | 18/12/2026 | 18/12/2026 | 18/12/2026 | 18/12/2026 | 18/12/2026 | 18/12/2026 | 18/12/2026 | 18/12/2026 |  |  |
|  | Defect ID |  |  |  |  |  |  |  |  |  |  |  |  |  |

## SettleReturn

| Function Code |  | SettleReturn |  |  | Function Name |  |  |  |  |  | SettleReturn(dueDate, returnedAt, condition, bookPrice, fineRate) : ReturnSettlement |  |  |  |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| Created By |  | Group 17 |  |  | Executed By |  |  |  |  |  | Group 17 |  |  |  |
| Lines of code |  | 61.0 |  |  | Lack of test cases |  |  |  |  |  | -3.9 |  |  |  |
| Test requirement |  | Kiểm tra kết hợp phạt quá hạn, đền bù hỏng/mất và tác động tồn kho khi trả (BR-05, BR-06, BR-09, BR-18) |  |  |  |  |  |  |  |  |  |  |  |  |
| Passed |  | Failed |  |  | Untested |  |  |  |  |  | N/A/B |  |  | Total Test Cases |
| 10 |  | 0 |  |  | 0 |  |  |  |  |  | 6 | 3 | 1 | 10 |
| | | | | | | | | | | | | | | |
|  |  |  |  |  | UTCID01 | UTCID02 | UTCID03 | UTCID04 | UTCID05 | UTCID06 | UTCID07 | UTCID08 | UTCID09 | UTCID10 |
| Condition | Điều kiện (Condition) |  |  |  |  |  |  |  |  |  |  |  |  |  |
|  | Tình trạng trả (condition) |  | Good | Sách nguyên vẹn | O | O |  |  |  |  |  |  |  |  |
|  | Tình trạng trả (condition) |  | Damaged | Sách hư hỏng nặng |  |  | O | O | O |  |  | O | O |  |
|  | Tình trạng trả (condition) |  | Lost | Mất sách |  |  |  |  |  | O | O |  |  |  |
|  | Tình trạng trả (condition) |  | (ReturnCondition)99 | Giá trị enum không hợp lệ |  |  |  |  |  |  |  |  |  | O |
| | | | | | | | | | | | | | | |
|  | Số ngày trễ / Giá sách / Đơn giá phạt |  | 0 ngày trễ | Trả đúng hạn | O |  | O | O |  | O |  | O | O | O |
|  | Số ngày trễ / Giá sách / Đơn giá phạt |  | 1 ngày trễ | Trễ 1 ngày lịch (5.000₫/ngày) |  |  |  |  |  |  | O |  |  |  |
|  | Số ngày trễ / Giá sách / Đơn giá phạt |  | 3 ngày trễ | Trễ 3 ngày lịch (5.000₫/ngày) |  | O |  |  | O |  |  |  |  |  |
|  | Số ngày trễ / Giá sách / Đơn giá phạt |  | price = 0 | Biên dưới giá sách = 0 ₫ |  |  | O |  |  |  |  |  |  |  |
|  | Số ngày trễ / Giá sách / Đơn giá phạt |  | price = 380.000 | Giá Clean Architecture (M3-10) | O | O |  | O | O | O | O |  | O | O |
|  | Số ngày trễ / Giá sách / Đơn giá phạt |  | price = -1 | Giá sách âm (< 0) |  |  |  |  |  |  |  | O |  |  |
|  | Số ngày trễ / Giá sách / Đơn giá phạt |  | fineRate = -1 | Đơn giá phạt âm (< 0) |  |  |  |  |  |  |  |  | O |  |
| | | | | | | | | | | | | | | |
| Confirm | Xác nhận (Confirm) |  |  |  |  |  |  |  |  |  |  |  |  |  |
|  | ReturnSettlement (Fines, CopyTransition) |  | Total = 0 \| Available (+1) | Không phạt, bản sao về kho (+1 tồn) | O |  |  |  |  |  |  |  |  |  |
|  | ReturnSettlement (Fines, CopyTransition) |  | Total = 15.000 \| Available (+1) | Chỉ 1 Fine Overdue 15.000₫, +1 tồn |  | O |  |  |  |  |  |  |  |  |
|  | ReturnSettlement (Fines, CopyTransition) |  | Total = 20.000 \| Withdrawn (0) | Đền bù = 0 + 20.000₫, Withdrawn (không +1 tồn) |  |  | O |  |  |  |  |  |  |  |
|  | ReturnSettlement (Fines, CopyTransition) |  | Total = 400.000 \| Withdrawn (0) | Đền bù = 380.000 + 20.000₫, Withdrawn |  |  |  | O |  | O |  |  |  |  |
|  | ReturnSettlement (Fines, CopyTransition) |  | Total = 415.000 \| Withdrawn (0) | 2 Fine (Overdue 15k + Damaged 400k), Withdrawn |  |  |  |  | O |  |  |  |  |  |
|  | ReturnSettlement (Fines, CopyTransition) |  | Total = 405.000 \| Withdrawn (0) | 2 Fine (Overdue 5k + Lost 400k), Withdrawn |  |  |  |  |  |  | O |  |  |  |
|  | ReturnSettlement (Fines, CopyTransition) |  | ArgumentOutOfRangeException | Từ chối tham số âm hoặc enum lạ |  |  |  |  |  |  |  | O | O | O |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| Result | Loại (N: Normal, B: Boundary, A: Abnormal) |  |  |  | N | N | B | N | N | N | N | A | A | A |
|  | Kết quả (P: Pass, F: Fail) |  |  |  | P | P | P | P | P | P | P | P | P | P |
|  | Ngày thực hiện |  |  |  | 18/12/2026 | 18/12/2026 | 18/12/2026 | 18/12/2026 | 18/12/2026 | 18/12/2026 | 18/12/2026 | 18/12/2026 | 18/12/2026 | 18/12/2026 |
|  | Defect ID |  |  |  |  |  |  |  |  |  |  |  |  |  |

## BorrowCheck

| Function Code |  | BorrowCheck |  |  | Function Name |  |  |  |  |  | Check(BorrowEligibilityContext reader, BusinessParameters parameters, int requestedCount) : RuleViolation? |  |  |  |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| Created By |  | Group 17 |  |  | Executed By |  |  |  |  |  | Group 17 |  |  |  |
| Lines of code |  | 36.0 |  |  | Lack of test cases |  |  |  |  |  | -6.4 |  |  |  |
| Test requirement |  | Kiểm tra đủ điều kiện mượn và thứ tự ưu tiên trả mã lỗi vi phạm 409 (BR-01, BR-07, BR-12, D-04, AC-03) |  |  |  |  |  |  |  |  |  |  |  |  |
| Passed |  | Failed |  |  | Untested |  |  |  |  |  | N/A/B |  |  | Total Test Cases |
| 10 |  | 0 |  |  | 0 |  |  |  |  |  | 2 | 5 | 3 | 10 |
| | | | | | | | | | | | | | | |
|  |  |  |  |  | UTCID01 | UTCID02 | UTCID03 | UTCID04 | UTCID05 | UTCID06 | UTCID07 | UTCID08 | UTCID09 | UTCID10 |
| Condition | Điều kiện (Condition) |  |  |  |  |  |  |  |  |  |  |  |  |  |
|  | Trạng thái & Chỉ số độc giả |  | Active \| 0 loans \| 0 debt | Độc giả sạch hoàn toàn | O |  |  |  |  |  |  |  | O | O |
|  | Trạng thái & Chỉ số độc giả |  | Active \| 4/5 loans | Biên dưới sát hạn mức MaxBooks=5 |  | O |  |  |  |  |  |  |  |  |
|  | Trạng thái & Chỉ số độc giả |  | Active \| 5/5 loans | Đạt đủ hạn mức 5/5 |  |  | O |  |  |  |  |  |  |  |
|  | Trạng thái & Chỉ số độc giả |  | Active \| 3/5 loans | Đang mượn 3/5 cuốn |  |  |  | O |  |  |  |  |  |  |
|  | Trạng thái & Chỉ số độc giả |  | Locked + debt + overdue | Tài khoản Locked kèm mọi lỗi khác |  |  |  |  | O |  |  |  |  |  |
|  | Trạng thái & Chỉ số độc giả |  | Active \| debt=5000 + overdue | Nợ phạt kèm phiếu quá hạn + vượt hạn mức |  |  |  |  |  | O |  |  |  |  |
|  | Trạng thái & Chỉ số độc giả |  | Active \| debt=0.01 | Biên nợ phạt nhỏ nhất > 0 |  |  |  |  |  |  | O |  |  |  |
|  | Trạng thái & Chỉ số độc giả |  | Active \| 1 overdue + 5/5 | Quá hạn kèm vượt hạn mức (không nợ) |  |  |  |  |  |  |  | O |  |  |
| | | | | | | | | | | | | | | |
|  | Số cuốn muốn mượn thêm (requestedCount) |  | 0.0 | Giá trị 0 bất thường (<= 0) |  |  |  |  |  |  |  |  | O |  |
|  | Số cuốn muốn mượn thêm (requestedCount) |  | -1.0 | Giá trị âm bất thường (< 0) |  |  |  |  |  |  |  |  |  | O |
|  | Số cuốn muốn mượn thêm (requestedCount) |  | 1.0 | Kiểm tra mặc định 1 cuốn | O | O | O |  | O | O | O | O |  |  |
|  | Số cuốn muốn mượn thêm (requestedCount) |  | 3.0 | Lập giỏ 3 cuốn (3 + 3 = 6 > 5) |  |  |  | O |  |  |  |  |  |  |
| | | | | | | | | | | | | | | |
| Confirm | Xác nhận (Confirm) |  |  |  |  |  |  |  |  |  |  |  |  |  |
|  | Kết quả trả về (RuleViolation?) |  | null (Đủ điều kiện) | Cho phép mượn | O | O |  |  |  |  |  |  |  |  |
|  | Kết quả trả về (RuleViolation?) |  | ACCOUNT_LOCKED | Ưu tiên 1: Tài khoản bị khóa |  |  |  |  | O |  |  |  |  |  |
|  | Kết quả trả về (RuleViolation?) |  | READER_HAS_UNPAID_FINES | Ưu tiên 2: Độc giả đang nợ tiền phạt |  |  |  |  |  | O | O |  |  |  |
|  | Kết quả trả về (RuleViolation?) |  | READER_HAS_OVERDUE_LOANS | Ưu tiên 3: Có phiếu mượn quá hạn |  |  |  |  |  |  |  | O |  |  |
|  | Kết quả trả về (RuleViolation?) |  | LOAN_LIMIT_EXCEEDED | Ưu tiên 4: Vượt hạn mức MaxBooks |  |  | O | O |  |  |  |  |  |  |
|  | Kết quả trả về (RuleViolation?) |  | ArgumentOutOfRangeException | Từ chối requestedCount <= 0 |  |  |  |  |  |  |  |  | O | O |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| Result | Loại (N: Normal, B: Boundary, A: Abnormal) |  |  |  | N | B | B | N | A | A | B | A | A | A |
|  | Kết quả (P: Pass, F: Fail) |  |  |  | P | P | P | P | P | P | P | P | P | P |
|  | Ngày thực hiện |  |  |  | 18/12/2026 | 18/12/2026 | 18/12/2026 | 18/12/2026 | 18/12/2026 | 18/12/2026 | 18/12/2026 | 18/12/2026 | 18/12/2026 | 18/12/2026 |
|  | Defect ID |  |  |  |  |  |  |  |  |  |  |  |  |  |

## RenewalEval

| Function Code |  | RenewalEval |  |  | Function Name |  |  |  |  |  | Evaluate(RenewalContext c) : Result<RenewalOutcome> |  |  |  |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| Created By |  | Group 17 |  |  | Executed By |  |  |  |  |  | Group 17 |  |  |  |
| Lines of code |  | 37.0 |  |  | Lack of test cases |  |  |  |  |  | -6.3 |  |  |  |
| Test requirement |  | Kiểm tra điều kiện gia hạn và thứ tự ưu tiên mã lỗi 409 theo BR-03 |  |  |  |  |  |  |  |  |  |  |  |  |
| Passed |  | Failed |  |  | Untested |  |  |  |  |  | N/A/B |  |  | Total Test Cases |
| 10 |  | 0 |  |  | 0 |  |  |  |  |  | 1 | 7 | 2 | 10 |
| | | | | | | | | | | | | | | |
|  |  |  |  |  | UTCID01 | UTCID02 | UTCID03 | UTCID04 | UTCID05 | UTCID06 | UTCID07 | UTCID08 | UTCID09 | UTCID10 |
| Condition | Điều kiện (Condition) |  |  |  |  |  |  |  |  |  |  |  |  |  |
|  | Trạng thái & Số lần đã gia hạn |  | Borrowed \| Renew=0 | Phiếu đang mượn, chưa từng gia hạn | O | O |  |  |  |  | O | O | O | O |
|  | Trạng thái & Số lần đã gia hạn |  | Returned | Phiếu đã trả sách |  |  | O |  |  |  |  |  |  |  |
|  | Trạng thái & Số lần đã gia hạn |  | Borrowed \| Renew=1 | Biên trên đã gia hạn 1 lần |  |  |  | O |  |  |  |  |  |  |
|  | Trạng thái & Số lần đã gia hạn |  | Borrowed \| Renew=2 | Vượt giới hạn gia hạn (>1) |  |  |  |  | O |  |  |  |  |  |
|  | Trạng thái & Số lần đã gia hạn |  | Overdue \| Renew=0 | Phiếu đã bị job đánh dấu Overdue |  |  |  |  |  | O |  |  |  |  |
| | | | | | | | | | | | | | | |
|  | Thời hạn / Nợ phạt / Đặt giữ bởi người khác |  | Trước hạn 3 ngày \| sạch | Còn hạn, không nợ, không ai đặt giữ | O |  |  |  |  |  |  |  |  |  |
|  | Thời hạn / Nợ phạt / Đặt giữ bởi người khác |  | Trong ngày DueDate (23:59 VN) | Biên cuối ngày DueDate (OverdueDays=0) |  | O |  |  |  |  |  |  |  |  |
|  | Thời hạn / Nợ phạt / Đặt giữ bởi người khác |  | Sau ngày DueDate (+1d) | Quá hạn lịch VN dù status vẫn Borrowed |  |  |  |  |  |  | O |  |  | O |
|  | Thời hạn / Nợ phạt / Đặt giữ bởi người khác |  | ReaderHasUnpaidFines = true | Độc giả đang có nợ phạt |  |  |  |  |  |  |  | O |  | O |
|  | Thời hạn / Nợ phạt / Đặt giữ bởi người khác |  | BookReservedByOthers = true | Đầu sách có đơn giữ của người khác |  |  |  |  |  |  |  |  | O | O |
| | | | | | | | | | | | | | | |
| Confirm | Xác nhận (Confirm) |  |  |  |  |  |  |  |  |  |  |  |  |  |
|  | Result<RenewalOutcome> |  | Ok (DueDate + 7d, Renew=1) | Gia hạn thành công thêm 7 ngày | O | O |  |  |  |  |  |  |  |  |
|  | Result<RenewalOutcome> |  | LOAN_ALREADY_RETURNED | Từ chối phiếu đã trả |  |  | O |  |  |  |  |  |  |  |
|  | Result<RenewalOutcome> |  | RENEWAL_LIMIT_REACHED | Hết lượt gia hạn (ưu tiên 1) |  |  |  | O | O |  |  |  |  |  |
|  | Result<RenewalOutcome> |  | LOAN_OVERDUE | Phiếu quá hạn (ưu tiên 2, thắng nợ/giữ) |  |  |  |  |  | O | O |  |  | O |
|  | Result<RenewalOutcome> |  | READER_HAS_UNPAID_FINES | Đang nợ tiền phạt (ưu tiên 3) |  |  |  |  |  |  |  | O |  |  |
|  | Result<RenewalOutcome> |  | BOOK_RESERVED_BY_OTHERS | Có người khác đặt giữ (ưu tiên 4) |  |  |  |  |  |  |  |  | O |  |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| Result | Loại (N: Normal, B: Boundary, A: Abnormal) |  |  |  | N | B | A | B | A | A | A | A | A | A |
|  | Kết quả (P: Pass, F: Fail) |  |  |  | P | P | P | P | P | P | P | P | P | P |
|  | Ngày thực hiện |  |  |  | 18/12/2026 | 18/12/2026 | 18/12/2026 | 18/12/2026 | 18/12/2026 | 18/12/2026 | 18/12/2026 | 18/12/2026 | 18/12/2026 | 18/12/2026 |
|  | Defect ID |  |  |  |  |  |  |  |  |  |  |  |  |  |

## BarcodeGen

| Function Code |  | BarcodeGen |  |  | Function Name |  |  |  |  |  | TryGenerate(startBarcode, count, maxLength, out barcodes, out error) : bool |  |  |  |  |  |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| Created By |  | Group 17 |  |  | Executed By |  |  |  |  |  | Group 17 |  |  |  |  |  |
| Lines of code |  | 74.0 |  |  | Lack of test cases |  |  |  |  |  | -4.6 |  |  |  |  |  |
| Test requirement |  | Kiểm tra sinh dãy barcode liên tiếp, zero-padding, hậu tố và giới hạn an toàn (BR-19, D-25, D-36) |  |  |  |  |  |  |  |  |  |  |  |  |  |  |
| Passed |  | Failed |  |  | Untested |  |  |  |  |  | N/A/B |  |  | Total Test Cases |  |  |
| 12 |  | 0 |  |  | 0 |  |  |  |  |  | 4 | 4 | 4 | 12 |  |  |
| | | | | | | | | | | | | | | | | |
|  |  |  |  |  | UTCID01 | UTCID02 | UTCID03 | UTCID04 | UTCID05 | UTCID06 | UTCID07 | UTCID08 | UTCID09 | UTCID10 | UTCID11 | UTCID12 |
| Condition | Điều kiện (Condition) |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |
|  | Mã vạch bắt đầu (startBarcode) |  | "LB-001" | Mã chuẩn 3 chữ số ở cuối | O |  |  |  | O | O | O | O |  |  |  |  |
|  | Mã vạch bắt đầu (startBarcode) |  | "LB-009" | Giữ zero-padding tràn sang 010 |  | O |  |  |  |  |  |  |  |  |  |  |
|  | Mã vạch bắt đầu (startBarcode) |  | "LB-10-A" | Có hậu tố chữ sau cụm số cuối |  |  | O |  |  |  |  |  |  |  |  |  |
|  | Mã vạch bắt đầu (startBarcode) |  | "99999999999999999999" | Số lớn vượt 64-bit (BigInteger) |  |  |  | O |  |  |  |  |  |  |  |  |
|  | Mã vạch bắt đầu (startBarcode) |  | "   " / null | Chuỗi rỗng hoặc khoảng trắng |  |  |  |  |  |  |  |  | O |  |  |  |
|  | Mã vạch bắt đầu (startBarcode) |  | "LB-ABC" | Không chứa chữ số nào |  |  |  |  |  |  |  |  |  | O |  |  |
|  | Mã vạch bắt đầu (startBarcode) |  | "A9" | Sinh 2 mã -> "A9", "A10" (kiểm maxLength) |  |  |  |  |  |  |  |  |  |  | O | O |
| | | | | | | | | | | | | | | | | |
|  | Số lượng (count) & Độ dài tối đa (maxLength) |  | count = 0 | Biên dưới bất hợp lệ (< 1) |  |  |  |  |  |  | O |  |  |  |  |  |
|  | Số lượng (count) & Độ dài tối đa (maxLength) |  | count = 1 | Biên dưới hợp lệ (= 1) |  |  |  |  | O |  |  |  |  |  |  |  |
|  | Số lượng (count) & Độ dài tối đa (maxLength) |  | count = 3 \| maxLen = 50 | Số lượng bình thường | O |  |  | O |  |  |  |  | O | O |  |  |
|  | Số lượng (count) & Độ dài tối đa (maxLength) |  | count = 2 \| maxLen = 50 | Sinh 2 mã nối tiếp |  | O | O |  |  |  |  |  |  |  |  |  |
|  | Số lượng (count) & Độ dài tối đa (maxLength) |  | count = 1000 \| maxLen = 50 | Biên trên MaxCount = 1000 |  |  |  |  |  | O |  |  |  |  |  |  |
|  | Số lượng (count) & Độ dài tối đa (maxLength) |  | count = 1001 | Vượt MaxCount (> 1000) |  |  |  |  |  |  |  | O |  |  |  |  |
|  | Số lượng (count) & Độ dài tối đa (maxLength) |  | count = 2 \| maxLen = 3 | Biên độ dài đúng bằng maxLength=3 ("A10") |  |  |  |  |  |  |  |  |  |  | O |  |
|  | Số lượng (count) & Độ dài tối đa (maxLength) |  | count = 2 \| maxLen = 2 | Sinh "A10" dài 3 > maxLength=2 |  |  |  |  |  |  |  |  |  |  |  | O |
| | | | | | | | | | | | | | | | | |
| Confirm | Xác nhận (Confirm) |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |
|  | Giá trị trả về (bool + barcodes) |  | true (LB-001..003 / A9..A10) | Sinh đủ dãy mã tăng dần hợp lệ | O | O | O | O | O | O |  |  |  |  | O |  |
|  | Giá trị trả về (bool + barcodes) |  | false (Lỗi phạm vi count) | Báo lỗi số bản phải từ 1..1000 |  |  |  |  |  |  | O | O |  |  |  |  |
|  | Giá trị trả về (bool + barcodes) |  | false (Thiếu/sai định dạng) | Báo lỗi nhập mã bắt đầu / thiếu cụm số |  |  |  |  |  |  |  |  | O | O |  |  |
|  | Giá trị trả về (bool + barcodes) |  | false (Vượt maxLength) | Báo lỗi mã vạch sinh ra vượt quá maxLength |  |  |  |  |  |  |  |  |  |  |  | O |
| | | | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | | | |
| Result | Loại (N: Normal, B: Boundary, A: Abnormal) |  |  |  | N | N | N | N | B | B | A | A | A | A | B | B |
|  | Kết quả (P: Pass, F: Fail) |  |  |  | P | P | P | P | P | P | P | P | P | P | P | P |
|  | Ngày thực hiện |  |  |  | 18/12/2026 | 18/12/2026 | 18/12/2026 | 18/12/2026 | 18/12/2026 | 18/12/2026 | 18/12/2026 | 18/12/2026 | 18/12/2026 | 18/12/2026 | 18/12/2026 | 18/12/2026 |
|  | Defect ID |  |  |  |  |  |  |  |  |  |  |  |  |  |  |  |

## CopyState

| Function Code |  | CopyState |  |  | Function Name |  |  |  |  |  | Apply(CopyStatus from, CopyEvent ev) : Result<CopyTransition> |  |  |  |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| Created By |  | Group 17 |  |  | Executed By |  |  |  |  |  | Group 17 |  |  |  |
| Lines of code |  | 56.0 |  |  | Lack of test cases |  |  |  |  |  | -4.4 |  |  |  |
| Test requirement |  | Kiểm tra chuyển trạng thái BookCopy, delta AvailableCopies (-1/0/+1) và lỗi đồng thời (BR-09, BR-13, BR-18, BR-39) |  |  |  |  |  |  |  |  |  |  |  |  |
| Passed |  | Failed |  |  | Untested |  |  |  |  |  | N/A/B |  |  | Total Test Cases |
| 10 |  | 0 |  |  | 0 |  |  |  |  |  | 6 | 4 | 0 | 10 |
| | | | | | | | | | | | | | | |
|  |  |  |  |  | UTCID01 | UTCID02 | UTCID03 | UTCID04 | UTCID05 | UTCID06 | UTCID07 | UTCID08 | UTCID09 | UTCID10 |
| Condition | Điều kiện (Condition) |  |  |  |  |  |  |  |  |  |  |  |  |  |
|  | Trạng thái hiện tại (CopyStatus from) |  | Available | Bản sao sẵn có trên kệ | O | O |  |  |  |  |  |  | O |  |
|  | Trạng thái hiện tại (CopyStatus from) |  | Reserved | Bản sao đang giữ cho đơn đặt |  |  | O | O |  |  |  |  |  |  |
|  | Trạng thái hiện tại (CopyStatus from) |  | Borrowed | Bản sao đang được mượn |  |  |  |  | O | O | O |  |  |  |
|  | Trạng thái hiện tại (CopyStatus from) |  | Withdrawn | Bản sao đã hỏng/mất khỏi kho |  |  |  |  |  |  |  | O |  | O |
| | | | | | | | | | | | | | | |
|  | Sự kiện (CopyEvent ev) |  | Reserve | Đặt giữ online | O |  |  |  |  |  | O |  |  |  |
|  | Sự kiện (CopyEvent ev) |  | BorrowAtCounter | Mượn trực tiếp tại quầy |  | O |  |  |  |  |  | O |  |  |
|  | Sự kiện (CopyEvent ev) |  | BorrowFromReservation | Mượn từ đơn giữ Confirmed |  |  | O |  |  |  |  |  |  |  |
|  | Sự kiện (CopyEvent ev) |  | ReleaseReservation | Hủy / Từ chối / Hết hạn đơn giữ |  |  |  | O |  |  |  |  |  | O |
|  | Sự kiện (CopyEvent ev) |  | ReturnGood | Trả sách tình trạng Tốt |  |  |  |  | O |  |  |  | O |  |
|  | Sự kiện (CopyEvent ev) |  | ReturnDamagedOrLost | Trả sách Hỏng hoặc Mất |  |  |  |  |  | O |  |  |  |  |
| | | | | | | | | | | | | | | |
| Confirm | Xác nhận (Confirm) |  |  |  |  |  |  |  |  |  |  |  |  |  |
|  | Result<CopyTransition> |  | Reserved (delta = -1) | Available -> Reserved, giảm 1 tồn | O |  |  |  |  |  |  |  |  |  |
|  | Result<CopyTransition> |  | Borrowed (delta = -1) | Available -> Borrowed, giảm 1 tồn |  | O |  |  |  |  |  |  |  |  |
|  | Result<CopyTransition> |  | Borrowed (delta = 0) | Reserved -> Borrowed, không trừ tồn lần 2 |  |  | O |  |  |  |  |  |  |  |
|  | Result<CopyTransition> |  | Available (delta = +1) | Về kho và tăng 1 tồn |  |  |  | O | O |  |  |  |  |  |
|  | Result<CopyTransition> |  | Withdrawn (delta = 0) | Loại khỏi lưu thông, không cộng tồn |  |  |  |  |  | O |  |  |  |  |
|  | Result<CopyTransition> |  | COPY_NOT_AVAILABLE | Lỗi 409 thao tác lấy bản sao không khả dụng |  |  |  |  |  |  | O | O |  |  |
|  | Result<CopyTransition> |  | CONCURRENCY_CONFLICT | Lỗi 409 thao tác nhả/trả bản sai trạng thái |  |  |  |  |  |  |  |  | O | O |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| | | | | | | | | | | | | | | |
| Result | Loại (N: Normal, B: Boundary, A: Abnormal) |  |  |  | N | N | N | N | N | N | A | A | A | A |
|  | Kết quả (P: Pass, F: Fail) |  |  |  | P | P | P | P | P | P | P | P | P | P |
|  | Ngày thực hiện |  |  |  | 18/12/2026 | 18/12/2026 | 18/12/2026 | 18/12/2026 | 18/12/2026 | 18/12/2026 | 18/12/2026 | 18/12/2026 | 18/12/2026 | 18/12/2026 |
|  | Defect ID |  |  |  |  |  |  |  |  |  |  |  |  |  |

## ReserveState

| Function Code |  | ReserveState |  |  | Function Name |  |  |  |  |  | Apply(ReservationStatus from, ReservationEvent ev) : Result<ReservationStatus> |  |  |  |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| Created By |  | Group 17 |  |  | Executed By |  |  |  |  |  | Group 17 |  |  |  |
| Lines of code |  | 42.0 |  |  | Lack of test cases |  |  |  |  |  | -5.8 |  |  |  |
| Test requirement |  | Kiểm tra mọi chuyển đổi hợp lệ của ReservationStatus và từ chối trạng thái cuối bằng RESERVATION_NOT_ACTIONABLE |  |  |  |  |  |  |  |  |  |  |  |  |
| Passed |  | Failed |  |  | Untested |  |  |  |  |  | N/A/B |  |  | Total Test Cases |
| 10 |  | 0 |  |  | 0 |  |  |  |  |  | 7 | 3 | 0 | 10 |
| | | | | | | | | | | | | | | |
|  |  |  |  |  | UTCID01 | UTCID02 | UTCID03 | UTCID04 | UTCID05 | UTCID06 | UTCID07 | UTCID08 | UTCID09 | UTCID10 |
| Condition | Điều kiện (Condition) |  |  |  |  |  |  |  |  |  |  |  |  |  |
|  | Trạng thái đơn (ReservationStatus from) |  | Pending | Đơn mới tạo chờ xác nhận | O | O | O |  | O |  |  | O |  |  |
|  | Trạng thái đơn (ReservationStatus from) |  | Confirmed | Đơn đã được thủ thư xác nhận |  |  |  | O |  | O | O |  |  |  |
|  | Trạng thái đơn (ReservationStatus from) |  | Rejected | Trạng thái cuối: Đã từ chối |  |  |  |  |  |  |  |  | O |  |
|  | Trạng thái đơn (ReservationStatus from) |  | Cancelled | Trạng thái cuối: Đã hủy |  |  |  |  |  |  |  |  |  | O |
| | | | | | | | | | | | | | | |
|  | Sự kiện (ReservationEvent ev) |  | Confirm | Thủ thư xác nhận đơn | O |  |  |  |  |  |  |  | O |  |
|  | Sự kiện (ReservationEvent ev) |  | Reject | Thủ thư từ chối đơn |  | O |  |  |  |  |  |  |  |  |
|  | Sự kiện (ReservationEvent ev) |  | Cancel | Độc giả hủy đơn |  |  | O | O |  |  |  |  |  | O |
|  | Sự kiện (ReservationEvent ev) |  | Expire | Job nền hết hạn giữ sách |  |  |  |  | O | O |  |  |  |  |
|  | Sự kiện (ReservationEvent ev) |  | Complete | Hoàn tất khi lập phiếu mượn |  |  |  |  |  |  | O | O |  |  |
| | | | | | | | | | | | | | | |
| Confirm | Xác nhận (Confirm) |  |  |  |  |  |  |  |  |  |  |  |  |  |
|  | Result<ReservationStatus> |  | Confirmed | Chuyển sang Confirmed | O |  |  |  |  |  |  |  |  |  |
|  | Result<ReservationStatus> |  | Rejected | Chuyển sang Rejected |  | O |  |  |  |  |  |  |  |  |
|  | Result<ReservationStatus> |  | Cancelled | Chuyển sang Cancelled |  |  | O | O |  |  |  |  |  |  |
|  | Result<ReservationStatus> |  | Expired | Chuyển sang Expired |  |  |  |  | O | O |  |  |  |  |
|  | Result<ReservationStatus> |  | Completed | Chuyển sang Completed |  |  |  |  |  |  | O |  |  |  |
|  | Result<ReservationStatus> |  | RESERVATION_NOT_ACTIONABLE | Từ chối 409 (Pending->Complete hoặc trạng thái cuối) |  |  |  |  |  |  |  | O | O | O |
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
| Result | Loại (N: Normal, B: Boundary, A: Abnormal) |  |  |  | N | N | N | N | N | N | N | A | A | A |
|  | Kết quả (P: Pass, F: Fail) |  |  |  | P | P | P | P | P | P | P | P | P | P |
|  | Ngày thực hiện |  |  |  | 18/12/2026 | 18/12/2026 | 18/12/2026 | 18/12/2026 | 18/12/2026 | 18/12/2026 | 18/12/2026 | 18/12/2026 | 18/12/2026 | 18/12/2026 |
|  | Defect ID |  |  |  |  |  |  |  |  |  |  |  |  |  |

## ReportPeriod

| Function Code |  | ReportPeriod |  |  | Function Name |  |  |  |  |  | Resolve(ReportRange range, DateTimeOffset now) : ReportPeriodWindow |  |  |  |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| Created By |  | Group 17 |  |  | Executed By |  |  |  |  |  | Group 17 |  |  |  |
| Lines of code |  | 70.0 |  |  | Lack of test cases |  |  |  |  |  | -1 |  |  |  |
| Test requirement |  | Kiểm tra cửa sổ kỳ hiện tại và kỳ trước cùng độ dài theo giờ Việt Nam (UC-14, D-14, D-19) |  |  |  |  |  |  |  |  |  |  |  |  |
| Passed |  | Failed |  |  | Untested |  |  |  |  |  | N/A/B |  |  | Total Test Cases |
| 8 |  | 0 |  |  | 0 |  |  |  |  |  | 3 | 1 | 4 | 8 |
| | | | | | | | | | | | | | | |
|  |  |  |  |  | UTCID01 | UTCID02 | UTCID03 | UTCID04 | UTCID05 | UTCID06 | UTCID07 | UTCID08 |  |  |
| Condition | Điều kiện (Condition) |  |  |  |  |  |  |  |  |  |  |  |  |  |
|  | Phạm vi báo cáo (ReportRange range) |  | Last3Months | 3 tháng gần nhất (gồm tháng hiện tại) | O | O |  |  |  |  | O |  |  |  |
|  | Phạm vi báo cáo (ReportRange range) |  | Last6Months | 6 tháng gần nhất |  |  | O |  |  |  |  |  |  |  |
|  | Phạm vi báo cáo (ReportRange range) |  | ThisYear | Từ tháng 1 năm hiện tại đến nay |  |  |  | O | O | O |  |  |  |  |
|  | Phạm vi báo cáo (ReportRange range) |  | (ReportRange)99 | Giá trị enum không hợp lệ |  |  |  |  |  |  |  | O |  |  |
| | | | | | | | | | | | | | | |
|  | Thời điểm hiện tại (now UTC -> VN UTC+7) |  | Tháng 1 (Biên dưới) | 2026-01-15 VN (chỉ có 1 tháng) |  |  |  | O |  |  |  |  |  |  |
|  | Thời điểm hiện tại (now UTC -> VN UTC+7) |  | Tháng 2 (Vắt qua năm trước) | 2026-02-10 VN (3 tháng: T12, T1, T2) |  | O |  |  |  |  |  |  |  |  |
|  | Thời điểm hiện tại (now UTC -> VN UTC+7) |  | Tháng 6 (Giữa năm) | 2026-06-20 VN (6 tháng đầu năm) |  |  |  |  | O |  |  |  |  |  |
|  | Thời điểm hiện tại (now UTC -> VN UTC+7) |  | Tháng 12 (Biên trên) | 2026-12-18 VN (12 tháng) | O |  | O |  |  | O |  | O |  |  |
|  | Thời điểm hiện tại (now UTC -> VN UTC+7) |  | 2026-02-28 17:00 UTC | Mốc đổi tháng: 00:00 VN ngày 01/03/2026 |  |  |  |  |  |  | O |  |  |  |
| | | | | | | | | | | | | | | |
| Confirm | Xác nhận (Confirm) |  |  |  |  |  |  |  |  |  |  |  |  |  |
|  | ReportPeriodWindow (Months, Current, Previous) |  | 1 tháng \| Prev = 1 tháng (T12/2025) | Số tháng khớp, kỳ trước liền kề đúng 1 tháng |  |  |  | O |  |  |  |  |  |  |
|  | ReportPeriodWindow (Months, Current, Previous) |  | 3 tháng \| Prev = 3 tháng | T12/2025..T02/2026 hoặc T10..T12 | O | O |  |  |  |  |  |  |  |  |
|  | ReportPeriodWindow (Months, Current, Previous) |  | 3 tháng tính tới 03/2026 | 00:00 VN 01/03 được tính vào tháng 3/2026 |  |  |  |  |  |  | O |  |  |  |
|  | ReportPeriodWindow (Months, Current, Previous) |  | 6 tháng \| Prev = 6 tháng | Kỳ hiện tại và kỳ trước đều dài 6 tháng |  |  | O |  | O |  |  |  |  |  |
|  | ReportPeriodWindow (Months, Current, Previous) |  | 12 tháng \| Prev = năm trước | Cả năm 2026 và đối chiếu năm 2025 |  |  |  |  |  | O |  |  |  |  |
|  | ReportPeriodWindow (Months, Current, Previous) |  | ArgumentOutOfRangeException | Từ chối enum ReportRange lạ |  |  |  |  |  |  |  | O |  |  |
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
| Result | Loại (N: Normal, B: Boundary, A: Abnormal) |  |  |  | N | B | N | B | N | B | B | A |  |  |
|  | Kết quả (P: Pass, F: Fail) |  |  |  | P | P | P | P | P | P | P | P |  |  |
|  | Ngày thực hiện |  |  |  | 18/12/2026 | 18/12/2026 | 18/12/2026 | 18/12/2026 | 18/12/2026 | 18/12/2026 | 18/12/2026 | 18/12/2026 |  |  |
|  | Defect ID |  |  |  |  |  |  |  |  |  |  |  |  |  |
