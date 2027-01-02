using Apex.ApexSharp;
using Apex.SObjects;
using Apex.System;
using MoxygenSharp.Moxygen;
using MoxygenSharp.Transpiler;
using NUnit.Framework;
using Assert = NUnit.Framework.Assert;

namespace MoxygenSharp.Tests;

public class CatalogSchemaTests
{
    private string dir;

    [SetUp]
    public void SetUp()
    {
        MoxygenBootstrap.Initialize();
        dir = Path.Combine(Path.GetTempPath(), "mxcat-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(dir, "src"));
    }

    [TearDown]
    public void TearDown() => Directory.Delete(dir, true);

    private void Put(string path, string text)
    {
        var full = Path.Combine(dir, "src", path);
        Directory.CreateDirectory(Path.GetDirectoryName(full));
        File.WriteAllText(full, text);
    }

    private string Transpile(string body)
    {
        Put("classes/Probe.cls", "public class Probe { public static void run() { " + body + " } }");
        var output = Path.Combine(dir, "out");
        var results = ApexTranspiler.ConvertDirectory(Path.Combine(dir, "src"), output, "UserApex", true);
        Assert.That(results.All(r => r.Success), string.Join(";", results.Select(r => r.Error)));
        var file = Path.Combine(output, "MoxygenCatalogObjects.cs");
        return File.Exists(file) ? File.ReadAllText(file) : "";
    }

    [Test]
    public void GeneratesOnlyReferencedObjectsAndTheirDependencies()
    {
        var code = Transpile("CareProgramEnrollee e = new CareProgramEnrollee(); String s = e.CareProgram.ProgramSponsor;");
        Assert.That(code, Does.Contain("class CareProgramEnrollee : SObject"));
        Assert.That(code, Does.Contain("class CareProgram : SObject"));
        Assert.That(code, Does.Not.Contain("class ClinicalServiceRequest"));
        Assert.That(code, Does.Not.Contain("class LoyaltyProgram"));
    }

    [Test]
    public void VariablesNamedLikeObjectsDoNotGenerate()
    {
        Assert.That(Transpile("Invoice__c invoice = new Invoice__c(); upsert invoice ExternalId__c;"), Does.Not.Contain("class Invoice :"));
    }

    [Test]
    public void InfersFromPermissionSetsAndProfiles()
    {
        Put("permissionsets/P.permissionset-meta.xml", "<PermissionSet><fieldPermissions><field>ProbeWidget.IsShiny</field></fieldPermissions><objectPermissions><object>ProbeWidget</object></objectPermissions></PermissionSet>");
        Put("profiles/A.profile-meta.xml", "<Profile><fieldPermissions><field>ProbeWidget.WidgetCount</field></fieldPermissions></Profile>");
        var code = Transpile("ProbeWidget w = new ProbeWidget();");
        Assert.That(code, Does.Contain("class ProbeWidget : SObject"));
        Assert.That(code, Does.Contain("bool? IsShiny"));
        Assert.That(code, Does.Contain("decimal? WidgetCount"));
    }

    [Test]
    public void KeepsHandWrittenObjects()
    {
        Put("moxygen-schema.json", "{\"objects\":{\"Account\":{\"fields\":{\"Industry\":{\"type\":\"int\"},\"ProbeExtra\":{\"type\":\"date\"}}}}}");
        var code = Transpile("Account a = new Account(); String i = a.Industry; Date d = a.ProbeExtra;");
        Assert.That(code, Does.Not.Contain("class Account :"));
        Assert.That(code, Does.Not.Contain(" Industry "));
        Assert.That(code, Does.Contain("Date ProbeExtra"));
    }

    [Test]
    public void RegistersUnreferencedObjectsLazily()
    {
        Assert.That(SchemaCatalog.GlobalDescribe().containsKey("ClinicalEncounter"), Is.False);
        Assert.That(SchemaCatalog.Contains("ClinicalEncounter"), Is.True);
        Assert.That(SchemaCatalog.GetType("ClinicalEncounter").getDescribe().getKeyPrefix(), Is.Not.EqualTo("000"));
        Assert.That(SchemaCatalog.Contains("NoSuchStandardThing"), Is.False);
    }

    public class OmniProcess { }

    [Test]
    public void ForNamePrefersRecordOverNestedUserClass()
    {
        SchemaCatalog.ActivateCatalogObject("OmniProcess", null, null);
        Assert.That(Apex.System.Type.forName("OmniProcess").newInstance(), Is.InstanceOf<SObject>());
        Assert.That(Apex.System.Type.forName("Schema.OmniProcess").newInstance(), Is.InstanceOf<SObject>());
    }

    [Test]
    public void QueriesThroughAccountLookup()
    {
        var a = new Account { Name = "Catalog Co" };
        Soql.insert(a);
        var e = SchemaCatalog.NewSObject("CareProgramEnrollee");
        e.put("Name", "E");
        e.put("AccountId", a.Id);
        Soql.insert(e);
        var row = Soql.query<SObject>("SELECT Account.Name FROM CareProgramEnrollee")[0];
        Assert.That(row.getSObject("Account")?.Name, Is.EqualTo("Catalog Co"), JSON.serialize(row) + JSON.serialize(e));
    }
}
