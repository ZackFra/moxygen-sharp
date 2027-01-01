using System;
using MoxygenSharp.Moxygen;
using NUnit.Framework;
using NUnit.Framework.Interfaces;

[assembly: NonParallelizable]
[assembly: MoxygenSharp.Coverage.Tests.ResetDatabase]

namespace MoxygenSharp.Coverage.Tests;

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
