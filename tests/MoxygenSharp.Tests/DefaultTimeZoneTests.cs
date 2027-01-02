using Apex.SObjects;
using Apex.System;
using MoxygenSharp.Moxygen;
using NUnit.Framework;
using Assert = NUnit.Framework.Assert;

namespace MoxygenSharp.Tests;

[NonParallelizable]
public class DefaultTimeZoneTests
{
    [TearDown]
    public void TearDown() => DefaultTimeZone.Configure(null);

    private static int Count(ID id, string literal) =>
        Database.query("SELECT Id FROM Account WHERE Id = '" + id + "' AND CreatedDate = " + literal).size();

    [TestCase("GMT", 0)]
    [TestCase("GMT+14:00", 14)]
    [TestCase("GMT-12:00", -12)]
    public void AllClocksShareTheDefaultZone(string zone, int hours)
    {
        DefaultTimeZone.Configure(zone);
        MoxygenBootstrap.Initialize();
        SecurityRuntime.Reset();

        Assert.That(UserInfo.getTimeZone().getID(), Is.EqualTo(zone));
        var today = Date.today();
        Assert.That(today, Is.EqualTo(new Date(DateTime.UtcNow.AddHours(hours))));
        Assert.That(Datetime.now().date(), Is.EqualTo(today));

        var midnight = Datetime.newInstance(today, Time.newInstance(0, 0, 0, 0));
        Assert.That(midnight.getTime(), Is.EqualTo(today.toDatetime().addHours(-hours).getTime()));
        Assert.That(Datetime.newInstance(today.year(), today.month(), today.day()), Is.EqualTo(midnight));
        Assert.That(Datetime.newInstance(today.year(), today.month(), today.day(), 0, 0, 0), Is.EqualTo(midnight));
        Assert.That(midnight.format(), Is.EqualTo(today.format() + " 00:00:00"));
        Assert.That(midnight.apexFormat("yyyy-MM-dd HH:mm"), Is.EqualTo(today.format() + " 00:00"));

        var account = new Account { Name = "Zone" };
        Database.insert(account);
        var formula = Formula.builder().withType(Account.SObjectType).withReturnType(FormulaEval.FormulaReturnType.DATE).withFormula("TODAY()").build();
        Assert.That(formula.evaluate(account), Is.EqualTo(today));

        foreach (var inside in new[] { midnight, midnight.addHours(23) })
        {
            Apex.System.Test.setCreatedDate(account.Id, inside);
            foreach (var literal in new[] { "TODAY", "THIS_WEEK", "THIS_MONTH", "THIS_QUARTER", "THIS_YEAR" })
                Assert.That(Count(account.Id, literal), Is.EqualTo(1), literal);
            Assert.That(Count(account.Id, "YESTERDAY"), Is.EqualTo(0));
        }

        Apex.System.Test.setCreatedDate(account.Id, midnight.addSeconds(-1));
        Assert.That(Count(account.Id, "TODAY"), Is.EqualTo(0));
        Assert.That(Count(account.Id, "YESTERDAY"), Is.EqualTo(1));
    }

    [Test]
    public void RunAsRestoresTheDefaultZone()
    {
        DefaultTimeZone.Configure("Asia/Tokyo");
        MoxygenBootstrap.Initialize();
        var user = new User { Id = ID.valueOf("005000000000999"), TimeZoneSidKey = "GMT" };
        using (SecurityRuntime.RunAs(user))
        {
            Assert.That(UserInfo.getTimeZone().getID(), Is.EqualTo("GMT"));
            Assert.That(Datetime.newInstance(2026, 1, 1).hourGmt(), Is.EqualTo(0));
        }

        Assert.That(UserInfo.getTimeZone().getID(), Is.EqualTo("Asia/Tokyo"));
        Assert.That(Datetime.newInstance(2026, 1, 1).hourGmt(), Is.EqualTo(15));
    }

    [Test]
    public void UnknownZoneIsRejected() =>
        Assert.Throws<ArgumentException>(() => DefaultTimeZone.Configure("Mars/Olympus"));
}
