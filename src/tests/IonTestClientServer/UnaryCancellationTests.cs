namespace IonTestClientServer;

using ion.runtime;
using IonTestClientServer.Streaming;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System.Net.Http.Headers;
using TestContracts;
using static Assert;

/// <summary>A unary service is told when its caller has left.</summary>
public class UnaryCancellationTests
{
    // Do returns nothing and DoIt returns a value: the generator has a template for each.
    [TestCase("Do")]
    [TestCase("DoIt")]
    public async Task ClientLeaving_CancelsTheService(string method)
    {
        var probe = new Probe();
        using var log = new LabLog();
        await using var root = new IonTestFactoryAsp();
        await using var factory = root.WithWebHostBuilder(b =>
        {
            b.ConfigureLogging(l => l.AddProvider(log));
            b.ConfigureServices(s => s.AddSingleton(probe).AddScoped<ITestBlobs, WaitingBlobs>());
        });
        using var client = factory.CreateClient();
        using var leave = new CancellationTokenSource();
        // 81 41 01: one argument, a byte string of one byte.
        using var content = new ByteArrayContent([0x81, 0x41, 0x01]);
        content.Headers.ContentType = new MediaTypeHeaderValue("application/ion");

        var call = client.PostAsync($"/ion/ITestBlobs/{method}.unary", content, leave.Token);
        await probe.Started.Task.WaitAsync(TimeSpan.FromSeconds(10));
        await leave.CancelAsync();

        CatchAsync<OperationCanceledException>(() => call);
        await probe.Cancelled.Task.WaitAsync(TimeSpan.FromSeconds(10));
        That(log.Lines(LogLevel.Error), Is.Empty);
    }

    public class Probe
    {
        public readonly TaskCompletionSource Started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public readonly TaskCompletionSource Cancelled = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    public class WaitingBlobs(Probe probe) : ITestBlobs
    {
        public async Task Do(IonBytes data, CancellationToken ct = default)
        {
            probe.Started.SetResult();
            try
            {
                await Task.Delay(TimeSpan.FromSeconds(30), ct);
            }
            catch (OperationCanceledException)
            {
                probe.Cancelled.SetResult();
                throw;
            }
        }

        public async Task<IonBytes> DoIt(IonBytes data, CancellationToken ct = default)
        {
            await Do(data, ct);
            return data;
        }

        public Task<IonBytes> DoIt2(IonBytes data, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<IonBytes> DoIt3(IonBytes data, CancellationToken ct = default) => throw new NotSupportedException();
    }
}
