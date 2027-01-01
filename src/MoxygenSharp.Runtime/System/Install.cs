namespace Apex.System;

public class Version
{
    private readonly int majorValue;
    private readonly int minorValue;
    private readonly int? patchValue;

    public Version(int major, int minor)
    {
        majorValue = major;
        minorValue = minor;
    }

    public Version(int major, int minor, int patch)
    {
        majorValue = major;
        minorValue = minor;
        patchValue = patch;
    }

    public int major() => majorValue;
    public int minor() => minorValue;
    public int? patch() => patchValue;

    public int compareTo(Version other)
    {
        if (other == null)
        {
            return 1;
        }

        var majorCompare = majorValue.CompareTo(other.majorValue);
        if (majorCompare != 0)
        {
            return majorCompare;
        }

        var minorCompare = minorValue.CompareTo(other.minorValue);
        if (minorCompare != 0)
        {
            return minorCompare;
        }

        return (patchValue ?? 0).CompareTo(other.patchValue ?? 0);
    }

    public override string ToString() =>
        patchValue.HasValue
            ? majorValue + "." + minorValue + "." + patchValue.Value
            : majorValue + "." + minorValue;

    public string toString() => ToString();
}

public interface InstallContext
{
    Version previousVersion();
    bool isUpgrade();
    bool isPush();
    ID installerId();
    ID organizationId();
}

public interface InstallHandler
{
    void onInstall(InstallContext context);
}

public sealed class LocalInstallContext : InstallContext
{
    private readonly Version previous;
    private readonly bool upgrade;
    private readonly bool push;
    private readonly ID installer;
    private readonly ID organization;

    public LocalInstallContext(Version previousVersion, bool isUpgrade, bool isPush)
        : this(previousVersion, isUpgrade, isPush, UserInfo.getUserId(), UserInfo.getOrganizationId())
    {
    }

    public LocalInstallContext(Version previousVersion, bool isUpgrade, bool isPush, ID installerId, ID organizationId)
    {
        previous = previousVersion;
        upgrade = isUpgrade;
        push = isPush;
        installer = installerId;
        organization = organizationId;
    }

    public Version previousVersion() => previous;
    public bool isUpgrade() => upgrade;
    public bool isPush() => push;
    public ID installerId() => installer;
    public ID organizationId() => organization;
}
