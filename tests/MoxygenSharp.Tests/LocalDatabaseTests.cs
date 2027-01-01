using Apex.ApexSharp;
using Apex.SObjects;
using Apex.System;
using Moxygen;
using MoxygenSharp.Moxygen;
using MoxygenSharp.Transpiler;
using NUnit.Framework;

namespace MoxygenSharp.Tests;

public class LocalDatabaseTests
{
    [SetUp]
    public void SetUp()
    {
        MoxygenBootstrap.Initialize();
    }

    [Test]
    public void InsertAndQueryAccountThroughMoxygen()
    {
        var account = new Account();
        account.Name = "Acme";
        Soql.insert(account);

        NUnit.Framework.Assert.That(account.Id, Is.Not.Null);
        var rows = Soql.query<Account>("SELECT Id, Name FROM Account WHERE Name = 'Acme'");
        NUnit.Framework.Assert.That(rows.size(), Is.EqualTo(1));
        NUnit.Framework.Assert.That(rows[0].Name, Is.EqualTo("Acme"));
        NUnit.Framework.Assert.That(MockDatabase.query("SELECT Id FROM Account").size(), Is.GreaterThanOrEqualTo(1));
    }

    [Test]
    public void TranspilesUserApexClass()
    {
        var apex = File.ReadAllText(Path.Combine(FindRepoRoot(), "samples", "hello", "classes", "AccountService.cls"));
        var csharp = ApexTranspiler.ConvertToCSharp(apex, "UserApex");
        NUnit.Framework.Assert.That(csharp, Does.Contain("class AccountService"));
        NUnit.Framework.Assert.That(csharp, Does.Contain("Soql.insert"));
        NUnit.Framework.Assert.That(csharp, Does.Contain("Soql.query<Account>"));
    }

    [Test]
    public void TranspilesDoubleLiteralsWithoutDecimalSuffix()
    {
        var apex = "public class DoubleLiteralProbe { public static Double twice(Double value) { return value + value; } public static void run() { Double d = 3.6; Decimal amount = 3.6; twice(3.6); } }";
        var csharp = ApexTranspiler.ConvertToCSharp(apex, "UserApex");
        NUnit.Framework.Assert.That(csharp, Does.Contain("double d = 3.6;"));
        NUnit.Framework.Assert.That(csharp, Does.Contain("decimal amount = 3.6m;"));
        NUnit.Framework.Assert.That(csharp, Does.Contain("twice(3.6)"));
        NUnit.Framework.Assert.That(csharp, Does.Not.Contain("double d = 3.6m"));
    }

    private static string FindRepoRoot()
    {
        var directory = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
        while (directory != null && !File.Exists(Path.Combine(directory.FullName, "MoxygenSharp.sln")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new DirectoryNotFoundException("Repository root not found");
    }
}
