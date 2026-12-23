namespace IonTestClientServer;

using ion.runtime;
using System.Formats.Cbor;
using static Assert;

/// <summary>
/// The nesting limit is Ion's, shared by all three runtimes. <see cref="CborReader"/> has a lower one
/// of its own (64), which must not refuse a payload Ion accepts.
/// </summary>
public class DepthLimitTests
{
    private static CborReader Nested(int depth)
        => new(Enumerable.Repeat((byte)0x81, depth).Append((byte)0x01).ToArray());

    [TestCase(65)]
    [TestCase(IonDecodeLimits.DefaultMaxDepth)]
    public void WithinTheLimit_IsAccepted(int depth)
    {
        var reader = Nested(depth);
        reader.SkipValueBounded();
        That(reader.BytesRemaining, Is.Zero);
    }

    [Test]
    public void PastTheLimit_IsADepthError()
        => Throws<IonDepthLimitException>(() => Nested(IonDecodeLimits.DefaultMaxDepth + 1).SkipValueBounded());
}
