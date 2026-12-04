using LIBERO.Services.Session;

namespace LIBERO.Services.Api;

/// <summary>
/// Gắn vòng đời token với phiên: mỗi khi phiên chuyển sang "chưa đăng nhập" thì xóa token, bất kể ai kết thúc phiên
/// (người dùng bấm Đăng xuất, hoặc <see cref="UiApiFailureHandler"/> sau 401/403). Nếu không, <see cref="BearerTokenHandler"/>
/// tiếp tục gửi JWT của người trước cho tới lần đăng nhập kế tiếp.
/// Đăng nhập thì không đụng tới token: adapter đăng nhập ghi token trước khi bắt đầu phiên.
/// </summary>
public static class SessionTokenBinding
{
    public static void Attach(ISessionContext session, ITokenStore tokens)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(tokens);

        session.SessionChanged += (_, _) =>
        {
            if (!session.IsSignedIn)
                tokens.Clear();
        };
    }
}
