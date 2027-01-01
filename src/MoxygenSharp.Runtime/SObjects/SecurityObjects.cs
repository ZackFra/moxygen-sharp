using Apex.System;

namespace Apex.SObjects;

public class ObjectPermissions : SObject
{
    public ObjectPermissions() : base("ObjectPermissions") { }
    public static Apex.System.SObjectType SObjectType => SchemaCatalog.GetType("ObjectPermissions");
    public static Apex.System.SObjectType getSObjectType() => SObjectType;
    public ID ParentId { get => DataCompatRuntime.AsId(get("ParentId")); set => put("ParentId", value); }
    public PermissionSet Parent => getSObject("Parent") as PermissionSet;
    public string SobjectType { get => get("SobjectType") as string; set => put("SobjectType", value); }
    public bool PermissionsCreate { get => get("PermissionsCreate") is true; set => put("PermissionsCreate", value); }
    public bool PermissionsRead { get => get("PermissionsRead") is true; set => put("PermissionsRead", value); }
    public bool PermissionsEdit { get => get("PermissionsEdit") is true; set => put("PermissionsEdit", value); }
    public bool PermissionsDelete { get => get("PermissionsDelete") is true; set => put("PermissionsDelete", value); }
    public bool PermissionsViewAllRecords { get => get("PermissionsViewAllRecords") is true; set => put("PermissionsViewAllRecords", value); }
    public bool PermissionsModifyAllRecords { get => get("PermissionsModifyAllRecords") is true; set => put("PermissionsModifyAllRecords", value); }
}

public class FieldPermissions : SObject
{
    public FieldPermissions() : base("FieldPermissions") { }
    public static Apex.System.SObjectType SObjectType => SchemaCatalog.GetType("FieldPermissions");
    public static Apex.System.SObjectType getSObjectType() => SObjectType;
    public ID ParentId { get => DataCompatRuntime.AsId(get("ParentId")); set => put("ParentId", value); }
    public PermissionSet Parent => getSObject("Parent") as PermissionSet;
    public string SobjectType { get => get("SobjectType") as string; set => put("SobjectType", value); }
    public string Field { get => get("Field") as string; set => put("Field", value); }
    public bool PermissionsRead { get => get("PermissionsRead") is true; set => put("PermissionsRead", value); }
    public bool PermissionsEdit { get => get("PermissionsEdit") is true; set => put("PermissionsEdit", value); }
}

public partial class PermissionSet
{
    public ID ProfileId { get => DataCompatRuntime.AsId(get("ProfileId")); set => put("ProfileId", value); }
    public Profile Profile => getSObject("Profile") as Profile;
    public bool IsOwnedByProfile { get => get("IsOwnedByProfile") is true; set => put("IsOwnedByProfile", value); }
    public bool IsCustom { get => get("IsCustom") is true; set => put("IsCustom", value); }
    public bool PermissionsModifyAllData { get => get("PermissionsModifyAllData") is true; set => put("PermissionsModifyAllData", value); }
    public bool PermissionsViewAllData { get => get("PermissionsViewAllData") is true; set => put("PermissionsViewAllData", value); }
    public Apex.System.List<ObjectPermissions> ObjectPerms => StandardCustomFieldAccess.Children<ObjectPermissions>(this, "ObjectPerms");
    public Apex.System.List<FieldPermissions> FieldPerms => StandardCustomFieldAccess.Children<FieldPermissions>(this, "FieldPerms");
}

public partial class PermissionSetAssignment
{
    public PermissionSet PermissionSet => getSObject("PermissionSet") as PermissionSet;
    public User Assignee => getSObject("Assignee") as User;
}
