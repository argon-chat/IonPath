namespace ion.runtime;

using Microsoft.Extensions.DependencyInjection;
using network;
using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Runtime.CompilerServices;

public static class IonExecutorMetadataStorage
{
    [DynamicDependency(DynamicallyAccessedMemberTypes.All, typeof(IonExecutorMetadataStorage))]
    public static readonly Dictionary<string, Type> ServerTypes = new();
    [DynamicDependency(DynamicallyAccessedMemberTypes.All, typeof(IonExecutorMetadataStorage))]
    public static readonly Dictionary<string, Type> ClientTypes = new();

    // Two modules may declare a service of the same name, so the bare name does not identify one.
    private static readonly ConcurrentDictionary<Type, Type> ClientsByInterface = new();
    private static readonly ConcurrentDictionary<(Assembly, string? Namespace, string Name), Type> ExecutorsByModule = new();

    public static void AddExecutor<
        [DynamicallyAccessedMembers(
            DynamicallyAccessedMemberTypes.PublicConstructors |
            DynamicallyAccessedMemberTypes.Interfaces)] T>
        (string typeName)
    {
        if (typeof(T).GetInterfaces().Contains(typeof(IServiceExecutorRouter)) || typeof(T).GetInterfaces().Contains(typeof(IServiceStreamExecutorRouter)))
        {
            ServerTypes.TryAdd(typeName, typeof(T));
            ExecutorsByModule.TryAdd((typeof(T).Assembly, typeof(T).Namespace, typeName), typeof(T));
        }
    }

    public static void AddClient<
        [DynamicallyAccessedMembers(
            DynamicallyAccessedMemberTypes.PublicConstructors |
            DynamicallyAccessedMemberTypes.Interfaces)] T
    >(string typeName)
        where T : IIonService
    {
        ClientTypes.TryAdd(typeName, typeof(T));
        foreach (var contract in typeof(T).GetInterfaces())
            if (contract != typeof(IIonService) && contract.IsAssignableTo(typeof(IIonService)))
                ClientsByInterface.TryAdd(contract, typeof(T));
    }

    /// <summary>
    /// The executor generated beside <paramref name="contract"/>, or the only one known by the name
    /// when the executors were generated into a project of their own.
    /// </summary>
    private static Type FindExecutor(string serviceName, Type? contract)
    {
        if (contract is not null &&
            ExecutorsByModule.TryGetValue((contract.Assembly, contract.Namespace, serviceName), out var own))
            return own;
        return ServerTypes.TryGetValue(serviceName, out var type)
            ? type
            : throw new InvalidOperationException($"No executor is registered for service '{serviceName}'.");
    }

    public static IServiceExecutorRouter Take(string serviceName, Type? contract, AsyncServiceScope scope)
        => (IServiceExecutorRouter)Activator.CreateInstance(FindExecutor(serviceName, contract), scope)!;

    public static IServiceStreamExecutorRouter TakeStream(string serviceName, Type? contract, AsyncServiceScope scope)
        => (IServiceStreamExecutorRouter)Activator.CreateInstance(FindExecutor(serviceName, contract), scope)!;

    private static Type FindClient(Type contract)
    {
        if (ClientsByInterface.TryGetValue(contract, out var type))
            return type;

        // Clients register in their module's initializer, which has not run if nothing of the module was used yet.
        RuntimeHelpers.RunModuleConstructor(contract.Module.ModuleHandle);
        return ClientsByInterface.TryGetValue(contract, out type)
            ? type
            : throw new InvalidOperationException(
                $"No Ion client is registered for {contract.FullName}. Generate its module with the 'client' feature.");
    }

    public static IServiceExecutorRouter Take(string serviceName, AsyncServiceScope scope)
    {
        if (ServerTypes.TryGetValue(serviceName, out var type))
            return (IServiceExecutorRouter)Activator.CreateInstance(type, scope)!;
        throw new InvalidOperationException();
    }
    public static IServiceStreamExecutorRouter TakeStream(string serviceName, AsyncServiceScope scope)
    {
        if (ServerTypes.TryGetValue(serviceName, out var type))
            return (IServiceStreamExecutorRouter)Activator.CreateInstance(type, scope)!;
        throw new InvalidOperationException();
    }

    public static IIonService TakeClient(string serviceName, AsyncServiceScope scope, params object[] args)
    {
        if (ClientTypes.TryGetValue(serviceName, out var type))
            return (IIonService)ActivatorUtilities.CreateInstance(scope.ServiceProvider, type, args)!;
        throw new InvalidOperationException();
    }

    public static IIonService TakeClient(string serviceName, IServiceProvider provider, params object[] args)
    {
        if (ClientTypes.TryGetValue(serviceName, out var type))
            return (IIonService)ActivatorUtilities.CreateInstance(provider, type, args)!;
        throw new InvalidOperationException();
    }

    public static T TakeClient<
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] T
    >(AsyncServiceScope scope, params object[] args)
        where T : IIonService
    {
        return (T)ActivatorUtilities.CreateInstance(scope.ServiceProvider, FindClient(typeof(T)), args)!;
    }

    public static T TakeClient<
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] T
    >(IServiceProvider provider, params object[] args)
        where T : IIonService
    {
        return (T)ActivatorUtilities.CreateInstance(provider, FindClient(typeof(T)), args)!;
    }
}