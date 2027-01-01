using System;
using MoxygenSharp.Moxygen;
using NUnit.Framework;
using NUnit.Framework.Interfaces;

[assembly: NonParallelizable]
[assembly: ApexSharp.Conformance.Tests.ResetDatabase]

namespace ApexSharp.Conformance.Tests;

public sealed class ResetDatabaseAttribute : Attribute, ITestAction
{
    public ActionTargets Targets => ActionTargets.Test;

    public void BeforeTest(ITest test)
    {
        MoxygenBootstrap.Reset();
    }

    public void AfterTest(ITest test)
    {
    }
}
