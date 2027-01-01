namespace Apex.ApexSharp.NUnit;

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct, AllowMultiple = false)]
public sealed class TestFixtureAttribute : global::NUnit.Framework.TestFixtureAttribute { }

[AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
public sealed class TestAttribute : global::NUnit.Framework.TestAttribute { }

[AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
public sealed class SetUpAttribute : global::NUnit.Framework.SetUpAttribute { }

[AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
public sealed class TearDownAttribute : global::NUnit.Framework.TearDownAttribute { }
