namespace LIBERO.Models;

/// <summary>
/// 8 kiểu bìa sách thiết kế sẵn của LIBERO (mỗi kiểu một bảng màu và một hình riêng) + một kiểu dự phòng
/// tự sinh từ tên sách cho sách mới chưa có kiểu bìa hoặc ảnh bìa.
/// </summary>
public enum BookCoverStyle
{
    /// <summary>Cây nhị phân (thuật toán).</summary>
    Algorithms,

    /// <summary>Vòng tròn đồng tâm (kiến trúc phần mềm).</summary>
    Architecture,

    /// <summary>Mạng nơ-ron (trí tuệ nhân tạo).</summary>
    ArtificialIntelligence,

    /// <summary>Hình trụ xếp chồng (cơ sở dữ liệu).</summary>
    Database,

    /// <summary>Đường cung cầu (kinh tế).</summary>
    Economics,

    /// <summary>Cửa sổ xếp lớp (hệ điều hành).</summary>
    OperatingSystems,

    /// <summary>Quả địa cầu mạng (mạng máy tính).</summary>
    Networking,

    /// <summary>Hoa văn trống đồng (văn hóa Việt Nam).</summary>
    Culture,

    /// <summary>Dự phòng: màu chọn theo tên sách, hình hai khối xoay.</summary>
    Generic
}
