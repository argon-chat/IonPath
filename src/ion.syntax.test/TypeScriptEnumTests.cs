namespace ion.syntax.test;

using ion.compiler;
using ion.compiler.CodeGen;
using ion.runtime;

/// <summary>The shape of generated TypeScript enums, flags and unions; `tsc` has to accept it without assertions.</summary>
public class TypeScriptEnumTests
{
    private static string Generate(string source)
    {
        var context = CompilationContext.Create(["std"], [IonParser.Parse("shapes", source)]);
        Assert.That(new CompilationPipeline(context, null, null).Execute(), Is.True);
        var definitions = context.ProcessedModules.SelectMany(m => m.Definitions)
            .DistinctBy(d => d.name.Identifier).ToList();
        var generator = new IonTypeScriptGenerator("Gen");
        return generator.GenerateTypes(definitions) + generator.GenerateAllFormatters(definitions);
    }

    [TestCase("u8")]
    [TestCase("i8")]
    [TestCase("u16")]
    [TestCase("i16")]
    public void AnEnumOverABigintBase_IsAConstObject(string baseType)
    {
        var ts = Generate($"enum Tier: {baseType} {{ Free, Gold = 5 }}").ReplaceLineEndings("\n");

        Assert.That(ts, Does.Contain("export const Tier =\n{\n  Free: 0n,\n  Gold: 5n,\n} as const;\nexport type Tier = (typeof Tier)[keyof typeof Tier];"));
        Assert.That(ts, Does.Not.Contain("export enum").And.Not.Contain("as any").And.Not.Contain("as unknown"));
    }

    [Test]
    public void SmallerEnumsFlagsAndUnions_NeedNoAssertions()
    {
        var ts = Generate("enum E: u1 { A, B } flags P: u2 { A = 1, B = 2 } union U { X(), Y(b: i4) }");

        Assert.That(ts, Does.Contain("export enum E").And.Contain("export enum P"));
        Assert.That(ts, Does.Not.Contain("as any").And.Not.Contain("as unknown").And.Not.Contain("value as").And.Not.Contain("value!"));
    }
}
