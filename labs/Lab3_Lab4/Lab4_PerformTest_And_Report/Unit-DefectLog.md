# Unit Test Defect Log

Nguồn: `ac91923e-Unit_Test_Defect_Log.xls` — 1 sheet, được chuyển từ Excel sang Markdown.

Ghi chú: hình ảnh nhúng trong workbook không được đưa vào file này.

## Mục lục
- [Defects](#defects)

## Defects

Cập nhật 29/12/2026: DFID001–004 đã sửa trong `FormValidation.cs`; NUnit 72/72 pass, LogicHarness pass.

| Bug list |  |  |  |  |  |  |  |
|---|---|---|---|---|---|---|---|
| | | | | | | | |
| Defect ID | Module | Description | Type | Severity | Priority | Status | Created Date |
| DFID001 | FormValidation.IsValidEmail (LIBERO/Helpers/FormValidation.cs) | FormValidation.IsValidEmail("reader@lib..vn") returns true because EmailPattern (^[^\s@]+@[^\s@]+\.[^\s@]+$) accepts consecutive dots in the domain part (reproduced by FormValidationEmailTests.UTCID05_ConsecutiveDotsDomain_ShouldReturnFalse).<br>Expected result: Return false for malformed emails with consecutive dots, consistent with LIBERO.Api.Domain.EmailAddressRules.IsValid and RFC 5322. | Validation / Logic | Medium | Medium | Closed | 16-Dec-2026 |
| DFID002 | FormValidation.IsValidEmail (LIBERO/Helpers/FormValidation.cs) | FormValidation.IsValidEmail accepts a 101-character email exceeding ValidationLimits.EmailMaxLength (100) because the WPF helper does not check max length (reproduced by FormValidationEmailTests.UTCID06_EmailExceeding100Chars_ShouldReturnFalse).<br>Expected result: Return false when trimmed email length > 100 characters, matching AccountRules.ValidateEmail and DB constraint Users.Email VARCHAR(100). | Validation / Boundary | Medium | Medium | Closed | 16-Dec-2026 |
| DFID003 | FormValidation.IsValidPhone (LIBERO/Helpers/FormValidation.cs) | FormValidation.IsValidPhone("0912345678901") (13 digits) returns false because PhonePattern (^\+?\d{9,12}$) restricts length to 12 digits (reproduced by FormValidationPhoneTests.UTCID05_ThirteenDigitPhone_ShouldReturnTrue).<br>Expected result: Return true for 9 to 15 digits, matching ValidationLimits.PhoneMaxLength = 15 and backend ProfileRules.PhonePattern (^\d{9,15}$). | Validation / Boundary | Medium | Medium | Closed | 16-Dec-2026 |
| DFID004 | FormValidation.IsValidPhone (LIBERO/Helpers/FormValidation.cs) | FormValidation.IsValidPhone("+84912345678") returns true due to optional leading '\+?' in client regex, whereas backend ProfileRules.PhonePattern (^\d{9,15}$) rejects '+' and returns 400 validation error (reproduced by FormValidationPhoneTests.UTCID06_PlusPrefixedPhone_ShouldReturnFalseToMatchBackend).<br>Expected result: Client and server phone format validation must agree (reject '+' on client or normalize/allow '+' on server). | Validation / Integration Mismatch | Medium | Low | Closed | 16-Dec-2026 |
