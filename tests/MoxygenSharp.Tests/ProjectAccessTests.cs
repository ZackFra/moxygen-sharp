using Apex.System;
using MoxygenSharp.Transpiler;
using NUnit.Framework;
using Assert = NUnit.Framework.Assert;

namespace MoxygenSharp.Tests;

[NonParallelizable]
public class ProjectAccessTests
{
    private string dir;

    [SetUp]
    public void SetUp()
    {
        dir = Path.Combine(Path.GetTempPath(), "mx-access-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(dir, "src", "customMetadata"));
    }

    [TearDown]
    public void TearDown()
    {
        ProjectNamespace.Register(null);
        Directory.Delete(dir, true);
    }

    [Test]
    public void NamespaceAcceptsEitherSpelling()
    {
        ProjectNamespace.Register("acme");
        Assert.That(ProjectNamespace.Qualified("Thing__c"), Is.EqualTo("acme__Thing__c"));
        Assert.That(ProjectNamespace.Qualified("Name"), Is.EqualTo("Name"));
        Assert.That(ProjectNamespace.Qualified("other__Thing__c"), Is.EqualTo("other__Thing__c"));
        Assert.That(ProjectNamespace.Local("ACME__Thing__c"), Is.EqualTo("Thing__c"));
        var row = new SObject("Thing__c");
        row.put("acme__Value__c", "v");
        Assert.That(row.get("Value__c"), Is.EqualTo("v"));
        Assert.That(row.get("acme__Value__c"), Is.EqualTo("v"));
    }

    [Test]
    public void EmitsNamespaceRegistration()
    {
        File.WriteAllText(Path.Combine(dir, "sfdx-project.json"), "{\"namespace\":\"acme\",\"packageDirectories\":[{\"path\":\"src\"}]}");
        File.WriteAllText(Path.Combine(dir, "src", "One.cls"), "public class One { public String getName() { return 'x'; } public static String n(Schema.DescribeSObjectResult d) { return d.getName(); } }");
        var output = Path.Combine(dir, "out");
        ApexTranspiler.ConvertDirectory(Path.Combine(dir, "src"), output, "UserApex", true);
        Assert.That(File.ReadAllText(Path.Combine(output, "MoxygenProjectAccess.cs")), Does.Contain("ProjectNamespace.Register(\"acme\")"));
        var code = File.ReadAllText(Path.Combine(output, "One.cs"));
        Assert.That(code, Does.Contain("d.MxName()"));
        Assert.That(code, Does.Contain("string MxName() => getName();"));
    }

    [Test]
    public void NilMetadataValuesAreNull()
    {
        File.WriteAllText(Path.Combine(dir, "src", "customMetadata", "Thing.Row.md-meta.xml"),
            "<CustomMetadata xmlns=\"http://soap.sforce.com/2006/04/metadata\" xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\"><label>Row</label><values><field>Empty__c</field><value xsi:nil=\"true\"/></values></CustomMetadata>");
        var row = MetadataSupport.ReadCustomMetadata(new[] { Path.Combine(dir, "src") })[0];
        Assert.That(row.Fields["Empty__c"], Is.Null);
    }
}
