namespace ion.syntax.test;

using ion.compiler;
using ion.runtime;

/// <summary>Arguments are sent by position, so moving one is a breaking change that types alone do not show.</summary>
public class LockArgumentOrderTests
{
    private static CompilationContext Compile(string source, IonSchemaLock? existing = null)
    {
        var context = CompilationContext.Create(["std"], [IonParser.Parse("payments", source)]);
        new CompilationPipeline(context, null, existing).Execute();
        return context;
    }

    private static string[] Check(string before, string after)
    {
        var locked = SchemaLockGenerator.Generate("payments", Compile(before).ProcessedModules);
        return Compile(after, locked).Diagnostics.Where(d => d.Code == "ION0026").Select(d => d.Message).ToArray();
    }

    private const string Locked = "service Payments() { Transfer(from: string, to: string): bool; }";

    [Test]
    public void SwappedArgumentsOfTheSameType_AreAnError()
    {
        var errors = Check(Locked, "service Payments() { Transfer(to: string, from: string): bool; }");

        Assert.That(errors, Has.Length.EqualTo(1));
        Assert.That(errors[0], Does.Contain("arg 'from' moved from position 0 to 1").And.Contain("arg 'to' moved from position 1 to 0"));
    }

    [Test]
    public void AnArgumentTakingTheNameOfAnother_IsAnError()
        => Assert.That(Check(Locked, "service Payments() { Transfer(to: string, target: string): bool; }"), Has.Length.EqualTo(1));

    [Test]
    public void RenamingInPlace_IsFine()
        => Assert.That(Check(Locked, "service Payments() { Transfer(source: string, target: string): bool; }"), Is.Empty);
}
