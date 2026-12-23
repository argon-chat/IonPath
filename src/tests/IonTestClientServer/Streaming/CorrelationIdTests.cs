namespace IonTestClientServer.Streaming;

using System.Net;
using System.Net.Sockets;
using System.Text;

/// <summary>
/// Kestrel accepts a non-ASCII request header but refuses to write one, so such an ID is ignored
/// rather than echoed. Raw sockets over real Kestrel: neither HttpClient nor TestServer behaves so.
/// </summary>
public class CorrelationIdTests
{
    private static async Task<string> Send(Uri address, string request)
    {
        using var tcp = new TcpClient();
        await tcp.ConnectAsync(IPAddress.Loopback, address.Port);
        await using var stream = tcp.GetStream();
        await stream.WriteAsync(Encoding.UTF8.GetBytes(request));
        using var reader = new StreamReader(stream, Encoding.Latin1);
        return await reader.ReadToEndAsync().WaitAsync(TimeSpan.FromSeconds(10));
    }

    [TestCase("POST /ion/IUnknown/Get.unary", "X-Ion-Session-Id: é\r\n", "404")]
    [TestCase("POST /ion/IUnknown/Get.unary", "X-Ion-Correlation-Id: é\r\n", "404")]
    [TestCase("POST /ion.att", "X-Ion-Session-Id: é\r\n", "200")]
    [TestCase("POST /ion.att", "X-Ion-Correlation-Id: é\r\n", "200")]
    [TestCase("GET /ion/IUnknown/Get.ws?sid=%C3%A9", "", "412")]
    [TestCase("GET /ion/IUnknown/Get.ws?cid=%C3%A9", "", "412")]
    public async Task NonAsciiId_IsIgnored(string target, string header, string status)
    {
        await using var host = await LabHost.StartAsync(http3: false, plainHttp: true);

        var response = await Send(host.PlainBaseAddress,
            $"{target} HTTP/1.1\r\nHost: localhost\r\nConnection: close\r\nContent-Type: application/ion\r\nContent-Length: 1\r\n{header}\r\n\x01");

        Assert.That(response, Does.StartWith($"HTTP/1.1 {status} "));
        Assert.That(response, Does.Not.Contain("X-Ion-Session-Id"));
    }

    [Test]
    public async Task AsciiId_IsEchoed()
    {
        await using var host = await LabHost.StartAsync(http3: false, plainHttp: true);

        var response = await Send(host.PlainBaseAddress,
            "GET /ion/IUnknown/Get.ws?sid=tab-1 HTTP/1.1\r\nHost: localhost\r\nConnection: close\r\n\r\n");

        Assert.That(response, Does.Contain("X-Ion-Session-Id: tab-1"));
    }
}
