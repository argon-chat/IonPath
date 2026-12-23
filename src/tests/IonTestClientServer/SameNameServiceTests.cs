namespace IonTestClientServer
{
    using ion.runtime;
    using ion.runtime.client;
    using ion.runtime.network;
    using Microsoft.Extensions.DependencyInjection;
    using System.Formats.Cbor;

    /// <summary>Two modules may each declare a service of the same name.</summary>
    public class SameNameServiceTests
    {
        [OneTimeSetUp]
        public void Register()
        {
            // What the generated module initializers do.
            IonExecutorMetadataStorage.AddClient<SameNameA.Client>("ISameName");
            IonExecutorMetadataStorage.AddClient<SameNameB.Client>("ISameName");
            IonExecutorMetadataStorage.AddExecutor<SameNameA.Executor>("ISameName");
            IonExecutorMetadataStorage.AddExecutor<SameNameB.Executor>("ISameName");
        }

        [Test]
        public void EachContract_GetsItsOwnClient()
        {
            using var provider = new ServiceCollection().BuildServiceProvider();
            var client = IonClient.Create(new HttpClient(), null!);

            Assert.That(client.ForService<SameNameA.ISameName>(provider), Is.TypeOf<SameNameA.Client>());
            Assert.That(client.ForService<SameNameB.ISameName>(provider), Is.TypeOf<SameNameB.Client>());
        }

        [Test]
        public void UnknownContract_IsNamedInTheError()
        {
            using var provider = new ServiceCollection().BuildServiceProvider();
            var e = Assert.Throws<InvalidOperationException>(
                () => IonClient.Create(new HttpClient(), null!).ForService<SameNameB.INoClient>(provider))!;
            Assert.That(e.Message, Does.Contain("SameNameB.INoClient"));
        }

        [Test]
        public async Task Server_UsesTheExecutorOfTheServedModule()
        {
            await using var provider = new ServiceCollection().BuildServiceProvider();
            await using var scope = provider.CreateAsyncScope();

            Assert.That(IonExecutorMetadataStorage.Take("ISameName", typeof(SameNameA.ISameName), scope), Is.TypeOf<SameNameA.Executor>());
            Assert.That(IonExecutorMetadataStorage.Take("ISameName", typeof(SameNameB.ISameName), scope), Is.TypeOf<SameNameB.Executor>());
        }

        [Test]
        public void ServingBoth_IsRefusedAtRegistration()
        {
            var e = Assert.Throws<InvalidOperationException>(() => new ServiceCollection().AddIonProtocol(i => i
                .AddService<SameNameA.ISameName, SameNameA.Client>()
                .AddService<SameNameB.ISameName, SameNameB.Client>()))!;
            Assert.That(e.Message, Does.Contain("SameNameA.ISameName").And.Contain("SameNameB.ISameName"));
        }

        [Test]
        public void ServingOneAndCallingTheOther_IsFine()
            => Assert.DoesNotThrow(() => new ServiceCollection()
                .AddScoped<SameNameA.ISameName, SameNameA.Client>()
                .AddIonProtocol(i => i.AddService<SameNameB.ISameName, SameNameB.Client>()));
    }
}

namespace SameNameA
{
    using ion.runtime;
    using ion.runtime.network;
    using Microsoft.Extensions.DependencyInjection;
    using System.Formats.Cbor;

    public interface ISameName : IIonService;

    public class Client(ion.runtime.client.IonClientContext context) : ISameName
    {
        public ion.runtime.client.IonClientContext Context => context;
    }

    public class Executor(AsyncServiceScope scope) : IServiceExecutorRouter
    {
        public AsyncServiceScope Scope => scope;
        public Task RouteExecuteAsync(string methodName, CborReader reader, CborWriter writer, CancellationToken ct = default) => Task.CompletedTask;
    }
}

namespace SameNameB
{
    using ion.runtime;
    using ion.runtime.network;
    using Microsoft.Extensions.DependencyInjection;
    using System.Formats.Cbor;

    public interface ISameName : IIonService;

    public interface INoClient : IIonService;

    public class Client(ion.runtime.client.IonClientContext context) : ISameName
    {
        public ion.runtime.client.IonClientContext Context => context;
    }

    public class Executor(AsyncServiceScope scope) : IServiceExecutorRouter
    {
        public AsyncServiceScope Scope => scope;
        public Task RouteExecuteAsync(string methodName, CborReader reader, CborWriter writer, CancellationToken ct = default) => Task.CompletedTask;
    }
}
