namespace Apex.System;

public partial class Version
{
    private readonly int majorValue;
    private readonly int minorValue;
    private readonly int? patchValue;

    public Version(int major, int minor)
    {
        majorValue = Wide17CCompat.VersionPart(major, "Major version");
        minorValue = Wide17CCompat.VersionPart(minor, "Minor version");
    }

    public Version(int major, int minor, int patch)
    {
        majorValue = Wide17CCompat.VersionPart(major, "Major version");
        minorValue = Wide17CCompat.VersionPart(minor, "Minor version");
        patchValue = Wide17CCompat.VersionPart(patch, "Patch");
    }

    public int major() => majorValue;
    public int minor() => minorValue;
    public int? patch() => patchValue;

    public int compareTo(Version other)
    {
        Wide9MCompat.Arg(other, 1);
        if (majorValue != other.majorValue) return majorValue - other.majorValue;
        if (minorValue != other.minorValue) return minorValue - other.minorValue;
        return patchValue is { } a && other.patchValue is { } b ? a - b : 0;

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
