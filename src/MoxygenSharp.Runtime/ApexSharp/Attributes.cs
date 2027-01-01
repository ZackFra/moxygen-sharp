namespace Apex.ApexSharp.ApexAttributes;

[AttributeUsage(AttributeTargets.All, AllowMultiple = true)]
public sealed class WithSharingAttribute : Attribute { }

[AttributeUsage(AttributeTargets.All, AllowMultiple = true)]
public sealed class WithoutSharingAttribute : Attribute { }

[AttributeUsage(AttributeTargets.All, AllowMultiple = true)]
public sealed class InheritedSharingAttribute : Attribute { }

[AttributeUsage(AttributeTargets.All, AllowMultiple = true)]
public sealed class SuppressWarningsAttribute : Attribute
{
    public SuppressWarningsAttribute(string warnings = null) { }
}

[AttributeUsage(AttributeTargets.All, AllowMultiple = true)]
public sealed class IsTestAttribute : Attribute { }

[AttributeUsage(AttributeTargets.All, AllowMultiple = true)]
public sealed class TestVisibleAttribute : Attribute { }

[AttributeUsage(AttributeTargets.All, AllowMultiple = true)]
public sealed class TestSetupAttribute : Attribute { }

[AttributeUsage(AttributeTargets.All, AllowMultiple = true)]
public sealed class ApexSharpGeneratedAttribute : Attribute { }

[AttributeUsage(AttributeTargets.All, AllowMultiple = true)]
public sealed class AuraEnabledAttribute : Attribute { }

[AttributeUsage(AttributeTargets.All, AllowMultiple = true)]
public sealed class FutureAttribute : Attribute
{
    public bool callout { get; set; }
}

[AttributeUsage(AttributeTargets.All, AllowMultiple = true)]
public sealed class InvocableMethodAttribute : Attribute { }

[AttributeUsage(AttributeTargets.All, AllowMultiple = true)]
public sealed class InvocableVariableAttribute : Attribute { }

[AttributeUsage(AttributeTargets.All, AllowMultiple = true)]
public sealed class RemoteActionAttribute : Attribute { }

[AttributeUsage(AttributeTargets.All, AllowMultiple = true)]
public sealed class ReadOnlyAttribute : Attribute { }

[AttributeUsage(AttributeTargets.All, AllowMultiple = true)]
public sealed class GlobalAttribute : Attribute { }

[AttributeUsage(AttributeTargets.All, AllowMultiple = true)]
public sealed class VirtualAttribute : Attribute { }

[AttributeUsage(AttributeTargets.All, AllowMultiple = true)]
public sealed class TransientAttribute : Attribute { }
