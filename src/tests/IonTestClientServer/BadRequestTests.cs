namespace IonTestClientServer;

using ion.runtime;
using IonTestClientServer.Streaming;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System.Formats.Cbor;
using System.Net;
using System.Net.Http.Headers;
using TestContracts;
using static Assert;

/// <summary>A caller's mistake is answered as one, and does not reach the server's error log.</summary>
public class BadRequestTests
{
    private LabLog _log = null!;
    private WebApplicationFactory<Program> _factory = null!;
    private HttpClient _client = null!;

    [SetUp]
    public void Setup()
    {
        _log = new LabLog();
        _factory = new IonTestFactoryAsp().WithWebHostBuilder(b =>
        {
            b.ConfigureLogging(l => l.AddProvider(_log));
            b.ConfigureServices(s => s.AddScoped<ITestBlobs, ThrowingBlobs>());
        });
        _client = _factory.CreateClient();
    }

    [TearDown]
    public void Teardown()
    {
        _client.Dispose();
        _factory.Dispose();
        _log.Dispose();
    }

    private async Task<(HttpResponseMessage Response, IonProtocolError Error)> Post(string path, string hex,
        params (string Name, string Value)[] headers)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = new ByteArrayContent(Convert.FromHexString(hex)) };
        request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/ion");
        foreach (var (name, value) in headers) request.Headers.TryAddWithoutValidation(name, value);
        var response = await _client.SendAsync(request);
        var body = await response.Content.ReadAsByteArrayAsync();
        return (response, response.IsSuccessStatusCode ? default : IonFormatterStorage<IonProtocolError>.Read(new CborReader(body)));
    }

    [TestCase("", TestName = "Empty body")]
    [TestCase("67617262616765", TestName = "Not an array")]
    [TestCase("81FF1337", TestName = "Garbage in the array")]
    [TestCase("8201", TestName = "Truncated")]
    [TestCase("8101", TestName = "Too few arguments")]
    [TestCase("82016161", TestName = "Wrong type")]
    public async Task UnreadableArguments_Are400(string hex)
    {
        var (response, error) = await Post("/ion/IMathInteraction/Add.unary", hex);

        That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        That(error.code, Is.EqualTo("BAD_REQUEST"));
        That(_log.Lines(LogLevel.Error), Is.Empty);
    }

    [Test]
    public async Task DecodeFailureOfTheService_Is500()
    {
        // 81 41 01: one argument, a byte string of one byte.
        var (response, error) = await Post("/ion/ITestBlobs/Do.unary", "814101");

        That(response.StatusCode, Is.EqualTo(HttpStatusCode.InternalServerError));
        That(error.code, Is.EqualTo("INTERNAL_ERROR"));
        That(_log.Lines(LogLevel.Error), Is.Not.Empty);
    }

    [TestCase("IUnknown/Get", "INTERFACE_NOT_FOUND")]
    [TestCase("IMathInteraction/Nope", "METHOD_NOT_FOUND")]
    [TestCase("IRandomStreamInteraction/Integer", "METHOD_NOT_FOUND")]
    public async Task UnknownTarget_Is404AndQuiet(string target, string code)
    {
        var (response, error) = await Post($"/ion/{target}.unary", "80");

        That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        That(error.code, Is.EqualTo(code));
        That(error.msg, Does.Contain(target.Split('/')[code == "METHOD_NOT_FOUND" ? 1 : 0]));
        That(_log.Lines(LogLevel.Information).Where(l => l.Contains("ion.runtime") || l.Contains("RPC")), Is.Empty);
    }

    public class ThrowingBlobs : ITestBlobs
    {
        public Task Do(IonBytes data, CancellationToken ct = default) => throw new IonDecodeException("the service's own");
        public Task<IonBytes> DoIt(IonBytes data, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<IonBytes> DoIt2(IonBytes data, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<IonBytes> DoIt3(IonBytes data, CancellationToken ct = default) => throw new NotSupportedException();
    }
}
