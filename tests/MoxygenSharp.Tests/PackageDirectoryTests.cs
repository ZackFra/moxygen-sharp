using MoxygenSharp.Transpiler;
using NUnit.Framework;
using Assert = NUnit.Framework.Assert;

namespace MoxygenSharp.Tests;

[NonParallelizable]
public class PackageDirectoryTests
{
    private string dir;

    [SetUp]
    public void SetUp()
    {
        dir = Path.Combine(Path.GetTempPath(), "mx-pkg-" + Guid.NewGuid().ToString("N"));
        Put("sfdx-project.json", "{\"packageDirectories\":[{\"path\":\"main\"},{\"path\":\"./examples\"}]}");
        Put("main/classes/One.cls", "public class One {}");
        Put("examples/classes/Two.cls", "public class Two {}");
        Put("examples/customMetadata/Thing.Row.md-meta.xml", "<CustomMetadata xmlns=\"http://soap.sforce.com/2006/04/metadata\"><label>Row</label></CustomMetadata>");
        Put("other/Three.cls", "public class Three {}");
    }

    [TearDown]
    public void TearDown()
    {
        Environment.SetEnvironmentVariable(PackageDirectories.ExtraVariable, null);
        Environment.SetEnvironmentVariable(PackageDirectories.OnlyVariable, null);
        Directory.Delete(dir, true);
    }

    private void Put(string path, string text)
    {
        var full = Path.Combine(dir, path);
        Directory.CreateDirectory(Path.GetDirectoryName(full));
        File.WriteAllText(full, text);
    }

    private string Names(string sub) => string.Join(",", ApexTranspiler.ConvertDirectory(Path.Combine(dir, sub), Path.Combine(dir, "out"), "UserApex", true)
        .Select(r => Path.GetFileNameWithoutExtension(r.SourcePath)).OrderBy(n => n));

    [Test]
    public void IncludesEveryDeclaredDirectory()
    {
        Assert.That(Names(""), Is.EqualTo("One,Two"));
        Assert.That(Names("main"), Is.EqualTo("One,Two"));
        Assert.That(MetadataSupport.ReadCustomMetadata(PackageDirectories.Resolve(Path.Combine(dir, "main"))), Has.Count.EqualTo(1));
        Assert.That(Names("other"), Is.EqualTo("Three"));
    }

    [Test]
    public void HonorsExplicitDirectories()
    {
        Environment.SetEnvironmentVariable(PackageDirectories.ExtraVariable, Path.Combine(dir, "other"));
        Assert.That(Names("main"), Is.EqualTo("One,Three,Two"));
        Environment.SetEnvironmentVariable(PackageDirectories.OnlyVariable, "1");
        Assert.That(Names("main"), Is.EqualTo("One,Three"));
    }
}
