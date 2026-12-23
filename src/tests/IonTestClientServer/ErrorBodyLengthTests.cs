namespace IonTestClientServer;

using ion.runtime;
using System.Buffers;
using System.Formats.Cbor;
using System.Net;
using System.Net.Http.Headers;
using static Assert;

/// <summary>
/// An error body is exactly one CBOR value. The serializer encodes into a pooled buffer, which is
/// larger than asked for and not cleared, so anything after that value is memory of other code.
/// </summary>
public class ErrorBodyLengthTests
{
    private static readonly IonProtocolError LongError = new("INTERFACE_NOT_FOUND", new string('A', 2100));

    private static byte[] Expected(IonProtocolError error)
    {
        var writer = new CborWriter();
        IonFormatterStorage<IonProtocolError>.Write(writer, error);
        return writer.Encode();
    }

    /// <summary>Leaves recognizable bytes in the pooled buffer the serializer is about to rent.</summary>
    private static void DirtyPool(int size)
    {
        var rented = ArrayPool<byte>.Shared.Rent(size);
        rented.AsSpan().Fill(0xEE);
        ArrayPool<byte>.Shared.Return(rented);
    }

    [Test]
    public void Serialize_PassesOnlyWrittenBytes()
    {
        var expected = Expected(LongError);
        DirtyPool(expected.Length);

        byte[] actual = [];
        IonBinarySerializer.Serialize(LongError, memory => actual = memory.ToArray());

        That(actual, Is.EqualTo(expected));
    }

    [Test]
    public async Task SerializeAsync_PassesOnlyWrittenBytes()
    {
        var expected = Expected(LongError);
        DirtyPool(expected.Length);

        byte[] actual = [];
        await IonBinarySerializer.SerializeAsync(LongError, memory =>
        {
            actual = memory.ToArray();
            return Task.CompletedTask;
        });

        That(actual, Is.EqualTo(expected));
    }

    [TestCase("POST", "/ion/IUnknown/Get.unary", "application/ion", HttpStatusCode.MethodNotAllowed)]
    [TestCase("POST", "/ion/IMathInteraction/Add.unary", "application/ion", null)]
    [TestCase("POST", "/ion.att", null, HttpStatusCode.UnsupportedMediaType)]
    [TestCase("GET", "/ion/IUnknown/Get.ws", null, null)]
    public async Task ErrorResponse_IsOneCborValue(string method, string path, string? contentType, HttpStatusCode? status)
    {
        await using var factory = new IonTestFactoryAsp();
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(new HttpMethod(method), path);
        if (contentType is not null)
        {
            request.Content = new ByteArrayContent([0x80]);
            request.Content.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        }

        using var response = await client.SendAsync(request);
        var body = await response.Content.ReadAsByteArrayAsync();

        That(response.IsSuccessStatusCode, Is.False);
        if (status is not null)
            That(response.StatusCode, Is.EqualTo(status));
        That(body, Is.Not.Empty);

        var reader = new CborReader(body, allowMultipleRootLevelValues: true);
        reader.SkipValue();
        That(reader.BytesRemaining, Is.Zero, "bytes after the error are leftover pool memory");
    }
}
