using System.Net;
using System.Net.Sockets;
using System.Text;

namespace LIBERO.Api.Tests.Infrastructure;

/// <summary>
/// Máy chủ SMTP giả tối giản trong tiến trình test, để tái hiện lỗi cấu hình mà Mailpit không tái hiện được:
/// <see cref="Mode.RejectAuth"/> quảng bá AUTH rồi từ chối mọi mật khẩu (535), <see cref="Mode.NoAuth"/> không quảng bá AUTH.
/// Không bao giờ nhận thư (không có DATA), nên mọi lần gửi qua máy chủ này đều thất bại.
/// </summary>
public sealed class FakeSmtpServer : IAsyncDisposable
{
    public enum Mode { RejectAuth, NoAuth }

    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly CancellationTokenSource _stop = new();
    private readonly Task _loop;
    private readonly Mode _mode;

    public FakeSmtpServer(Mode mode)
    {
        _mode = mode;
        _listener.Start();
        _loop = Task.Run(AcceptLoopAsync);
    }

    public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;

    private async Task AcceptLoopAsync()
    {
        try
        {
            while (!_stop.IsCancellationRequested)
            {
                var client = await _listener.AcceptTcpClientAsync(_stop.Token);
                _ = Task.Run(() => ServeAsync(client));
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (ObjectDisposedException)
        {
        }
    }

    private async Task ServeAsync(TcpClient client)
    {
        using (client)
        {
            try
            {
                var stream = client.GetStream();
                using var reader = new StreamReader(stream, Encoding.ASCII);
                await using var writer = new StreamWriter(stream, Encoding.ASCII) { NewLine = "\r\n", AutoFlush = true };
                await writer.WriteLineAsync("220 fake.smtp ESMTP");
                while (await reader.ReadLineAsync(_stop.Token) is { } line)
                {
                    var command = line.Split(' ')[0].ToUpperInvariant();
                    switch (command)
                    {
                        case "EHLO":
                            if (_mode == Mode.RejectAuth)
                            {
                                await writer.WriteLineAsync("250-fake.smtp");
                                await writer.WriteLineAsync("250 AUTH PLAIN LOGIN");
                            }
                            else
                            {
                                await writer.WriteLineAsync("250 fake.smtp");
                            }
                            break;
                        case "HELO":
                            await writer.WriteLineAsync("250 fake.smtp");
                            break;
                        case "AUTH":
                            await writer.WriteLineAsync("535 5.7.8 Authentication credentials invalid");
                            break;
                        case "QUIT":
                            await writer.WriteLineAsync("221 bye");
                            return;
                        default:
                            await writer.WriteLineAsync("503 5.5.1 Bad sequence");
                            break;
                    }
                }
            }
            catch (Exception ex) when (ex is IOException or OperationCanceledException or ObjectDisposedException)
            {
            }
        }
    }

    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync();
        _listener.Stop();
        try
        {
            await _loop;
        }
        catch (OperationCanceledException)
        {
        }

        _stop.Dispose();
    }
}
