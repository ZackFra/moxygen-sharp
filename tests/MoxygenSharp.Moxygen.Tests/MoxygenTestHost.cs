using System;
using MoxygenSharp.Moxygen;
using NUnit.Framework;
using NUnit.Framework.Interfaces;

[assembly: NonParallelizable]
[assembly: MoxygenSharp.Moxygen.Tests.ResetDatabase]

namespace MoxygenSharp.Moxygen.Tests;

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
