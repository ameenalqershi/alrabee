using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using System.Text;

namespace AlRabee.SmtpTests;

/// <summary>Disposable test-only SMTP server. Accepts only loopback connections and synthetic mail.</summary>
internal sealed class LoopbackSmtpServer : IAsyncDisposable
{
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly CancellationTokenSource _stop = new(TimeSpan.FromSeconds(30));
    private readonly X509Certificate2? _certificate;

    public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;
    public Task Completion { get; }
    public bool UsedTls { get; private set; }
    public bool AuthenticationSeen { get; private set; }
    public string? Recipient { get; private set; }
    public string? Message { get; private set; }

    public LoopbackSmtpServer(X509Certificate2? certificate)
    {
        _certificate = certificate;
        _listener.Start();
        Completion = ServeAsync();
    }

    private async Task ServeAsync()
    {
        using var client = await _listener.AcceptTcpClientAsync(_stop.Token);
        await using var network = client.GetStream();
        await using var tls = new SslStream(network, leaveInnerStreamOpen: true);
        Stream stream = network;

        async Task Send(string response)
        {
            var bytes = Encoding.ASCII.GetBytes(response + "\r\n");
            await stream.WriteAsync(bytes, _stop.Token);
            await stream.FlushAsync(_stop.Token);
        }

        async Task<string?> Read()
        {
            var bytes = new List<byte>();
            var one = new byte[1];
            while (bytes.Count < 65536)
            {
                if (await stream.ReadAsync(one, _stop.Token) == 0)
                    return bytes.Count == 0 ? null : Encoding.ASCII.GetString(bytes.ToArray());
                if (one[0] == '\n')
                    return Encoding.ASCII.GetString(bytes.ToArray()).TrimEnd('\r');
                bytes.Add(one[0]);
            }
            throw new InvalidDataException("SMTP test line too long.");
        }

        await Send("220 localhost ESMTP test");
        while (await Read() is { } line)
        {
            if (line.StartsWith("EHLO ", StringComparison.OrdinalIgnoreCase))
            {
                if (!UsedTls && _certificate is not null)
                    await Send("250-localhost\r\n250 STARTTLS");
                else if (UsedTls)
                    await Send("250-localhost\r\n250 AUTH LOGIN");
                else
                    await Send("250 localhost");
            }
            else if (line.Equals("STARTTLS", StringComparison.OrdinalIgnoreCase) && _certificate is not null && !UsedTls)
            {
                await Send("220 Ready to start TLS");
                await tls.AuthenticateAsServerAsync(new SslServerAuthenticationOptions
                {
                    ServerCertificate = _certificate,
                    EnabledSslProtocols = SslProtocols.Tls12 | SslProtocols.Tls13
                }, _stop.Token);
                stream = tls;
                UsedTls = true;
            }
            else if (line.StartsWith("AUTH LOGIN", StringComparison.OrdinalIgnoreCase))
            {
                AuthenticationSeen = true;
                if (!UsedTls) throw new InvalidOperationException("Authentication attempted without TLS.");
                if (line.Equals("AUTH LOGIN", StringComparison.OrdinalIgnoreCase))
                {
                    await Send("334 VXNlcm5hbWU6");
                    _ = await Read();
                }
                await Send("334 UGFzc3dvcmQ6");
                _ = await Read();
                await Send("235 2.7.0 Authentication successful");
            }
            else if (line.StartsWith("MAIL FROM:", StringComparison.OrdinalIgnoreCase))
            {
                if (!UsedTls || !AuthenticationSeen) throw new InvalidOperationException("Unprotected submission.");
                await Send("250 OK");
            }
            else if (line.StartsWith("RCPT TO:", StringComparison.OrdinalIgnoreCase))
            {
                Recipient = line;
                await Send("250 OK");
            }
            else if (line.Equals("DATA", StringComparison.OrdinalIgnoreCase))
            {
                await Send("354 End data with <CRLF>.<CRLF>");
                var body = new StringBuilder();
                while (await Read() is { } data && data != ".")
                    body.AppendLine(data);
                Message = body.ToString();
                await Send("250 queued");
            }
            else if (line.Equals("QUIT", StringComparison.OrdinalIgnoreCase))
            {
                await Send("221 Bye");
                return;
            }
            else
                await Send("500 Unsupported command");
        }
    }

    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync();
        _listener.Stop();
        try { await Completion; }
        catch (OperationCanceledException) when (_stop.IsCancellationRequested) { }
        catch (SocketException) when (_stop.IsCancellationRequested) { }
        finally { _stop.Dispose(); }
    }
}
