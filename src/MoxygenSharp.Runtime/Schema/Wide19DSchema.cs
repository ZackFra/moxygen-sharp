namespace Apex.System
{
    public static partial class SchemaCatalog
    {
        private static void RegisterFeatureLicenseFields() => ExtendGenerated("User",
            Field("User", "UserPermissionsCallCenterAutoLogin", DisplayType.BOOLEAN),
            Field("User", "UserPermissionsInteractionUser", DisplayType.BOOLEAN),
            Field("User", "UserPermissionsJigsawProspectingUser", DisplayType.BOOLEAN),
            Field("User", "UserPermissionsKnowledgeUser", DisplayType.BOOLEAN),
            Field("User", "UserPermissionsMarketingUser", DisplayType.BOOLEAN),
            Field("User", "UserPermissionsOfflineUser", DisplayType.BOOLEAN),
            Field("User", "UserPermissionsSFContentUser", DisplayType.BOOLEAN),
            Field("User", "UserPermissionsSiteforceContributorUser", DisplayType.BOOLEAN),
            Field("User", "UserPermissionsSiteforcePublisherUser", DisplayType.BOOLEAN),
            Field("User", "UserPermissionsSupportUser", DisplayType.BOOLEAN),
            Field("User", "UserPermissionsWorkDotComUserFeature", DisplayType.BOOLEAN));
    }
}

namespace Apex.SObjects
{
    using Apex.System;

    public partial class User
    {
        public bool? UserPermissionsCallCenterAutoLogin { get => GeneratedFieldAccess.Flag(get("UserPermissionsCallCenterAutoLogin")); set => put("UserPermissionsCallCenterAutoLogin", value); }
        public bool? UserPermissionsInteractionUser { get => GeneratedFieldAccess.Flag(get("UserPermissionsInteractionUser")); set => put("UserPermissionsInteractionUser", value); }
        public bool? UserPermissionsJigsawProspectingUser { get => GeneratedFieldAccess.Flag(get("UserPermissionsJigsawProspectingUser")); set => put("UserPermissionsJigsawProspectingUser", value); }
        public bool? UserPermissionsKnowledgeUser { get => GeneratedFieldAccess.Flag(get("UserPermissionsKnowledgeUser")); set => put("UserPermissionsKnowledgeUser", value); }
        public bool? UserPermissionsMarketingUser { get => GeneratedFieldAccess.Flag(get("UserPermissionsMarketingUser")); set => put("UserPermissionsMarketingUser", value); }
        public bool? UserPermissionsOfflineUser { get => GeneratedFieldAccess.Flag(get("UserPermissionsOfflineUser")); set => put("UserPermissionsOfflineUser", value); }
        public bool? UserPermissionsSFContentUser { get => GeneratedFieldAccess.Flag(get("UserPermissionsSFContentUser")); set => put("UserPermissionsSFContentUser", value); }
        public bool? UserPermissionsSiteforceContributorUser { get => GeneratedFieldAccess.Flag(get("UserPermissionsSiteforceContributorUser")); set => put("UserPermissionsSiteforceContributorUser", value); }
        public bool? UserPermissionsSiteforcePublisherUser { get => GeneratedFieldAccess.Flag(get("UserPermissionsSiteforcePublisherUser")); set => put("UserPermissionsSiteforcePublisherUser", value); }
        public bool? UserPermissionsSupportUser { get => GeneratedFieldAccess.Flag(get("UserPermissionsSupportUser")); set => put("UserPermissionsSupportUser", value); }
        public bool? UserPermissionsWorkDotComUserFeature { get => GeneratedFieldAccess.Flag(get("UserPermissionsWorkDotComUserFeature")); set => put("UserPermissionsWorkDotComUserFeature", value); }
    }
}
