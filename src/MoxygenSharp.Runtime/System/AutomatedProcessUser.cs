using System.Text.RegularExpressions;
using Apex.SObjects;

namespace Apex.System;

// The Automated Process user that runs platform event triggers.
public static partial class SecurityRuntime
{
    internal static readonly ID AutomatedProcessId = ID.valueOf("005AUT000000001");
    // In an org this profile id is set, but the Profile row is not queryable.
    private static readonly ID AutomatedProcessProfileId = ID.valueOf("00eAUT000000001");
    private static readonly Regex AutomatedProcessQuery = new(@"'(Automated Process|AutomatedProcess|autoproc(@\w+)?)'", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    internal static bool IsAutomatedProcess => current != null && current.Id == AutomatedProcessId;

    private static void PrepareAutomatedProcess(string query)
    {
        if (query != null && query.IndexOf("auto", StringComparison.OrdinalIgnoreCase) >= 0 && AutomatedProcessQuery.IsMatch(query))
        {
            SeedAutomatedProcess();
        }
    }

    public static void PrepareAutomatedProcessBind(object value)
    {
        SeedBoundProfile(value);
        if (value is string text && (text.StartsWith("autoproc", StringComparison.OrdinalIgnoreCase) || text.Equals("Automated Process", StringComparison.OrdinalIgnoreCase) || text.Equals("AutomatedProcess", StringComparison.OrdinalIgnoreCase)))
            SeedAutomatedProcess();
    }

    private static SObject SeedAutomatedProcess()
    {
        var stored = Stored(AutomatedProcessId);
        if (stored != null) return stored;
        var org = UserInfo.getOrganizationId().ToString().ToLowerInvariant();
        var user = new User
        {
            Id = AutomatedProcessId,
            FirstName = "Automated",
            LastName = "Process",
            Name = "Automated Process",
            Alias = "autoproc",
            CommunityNickname = "automatedprocess",
            Username = "autoproc@" + org,
            Email = "noreply@" + org,
            UserType = "AutomatedProcess",
            IsActive = true,
            ProfileId = AutomatedProcessProfileId,
            TimeZoneSidKey = DefaultTimeZone.Id,
            LocaleSidKey = "en_US",
            LanguageLocaleKey = "en_US",
            EmailEncodingKey = "UTF-8"
        };
        LocalDatabase.StoreHandler?.Invoke(user);
        return user;
    }

    // The clock stays in the default zone, as for the default user.
    internal static IDisposable RunAsAutomatedProcess()
    {
        var previous = current;
        var zone = UserClock.Zone;
        current = SeedAutomatedProcess();
        UserClock.Use(null);
        return new Scope(() => { current = previous; UserClock.Zone = zone; });
    }
}
