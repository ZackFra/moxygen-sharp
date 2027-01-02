using Apex.SObjects;

namespace Apex.System;

public static partial class SchemaCatalog
{
    private static void RegisterSecurityObjects()
    {
        Factories["ObjectPermissions"] = () => new ObjectPermissions();
        RegisterStandard("ObjectPermissions", "110", PermissionFields("ObjectPermissions",
            "PermissionsCreate", "PermissionsRead", "PermissionsEdit", "PermissionsDelete", "PermissionsViewAllRecords", "PermissionsModifyAllRecords"),
            Array.Empty<ChildRelationshipDef>());

        Factories["FieldPermissions"] = () => new FieldPermissions();
        RegisterStandard("FieldPermissions", "01k", PermissionFields("FieldPermissions", "PermissionsRead", "PermissionsEdit")
            .Append(Field("FieldPermissions", "Field", DisplayType.PICKLIST)).ToArray(), Array.Empty<ChildRelationshipDef>());

        var set = Types["PermissionSet"];
        var describe = set.getDescribe();
        var map = describe.fields.getMap();
        foreach (var field in new[]
        {
            Field("PermissionSet", "ProfileId", DisplayType.REFERENCE, "Profile", "Profile"),
            Field("PermissionSet", "IsOwnedByProfile", DisplayType.BOOLEAN),
            Field("PermissionSet", "IsCustom", DisplayType.BOOLEAN),
            Field("PermissionSet", "Type", DisplayType.PICKLIST),
            Field("PermissionSet", "Description", DisplayType.STRING),
            Field("PermissionSet", "PermissionsModifyAllData", DisplayType.BOOLEAN),
            Field("PermissionSet", "PermissionsViewAllData", DisplayType.BOOLEAN)
        })
        {
            map.put(field.Name, new SObjectField(new DescribeFieldResult(field, set)));
        }

        describe.AddChildRelationship(new ChildRelationshipDef("ObjectPerms", "ObjectPermissions", "ParentId"));
        describe.AddChildRelationship(new ChildRelationshipDef("FieldPerms", "FieldPermissions", "ParentId"));
    }

    private static FieldDef[] PermissionFields(string name, params string[] flags) => SetupFields(name)
        .Append(Field(name, "ParentId", DisplayType.REFERENCE, "Parent", "PermissionSet"))
        .Append(Field(name, "SobjectType", DisplayType.PICKLIST))
        .Concat(flags.Select(flag => Field(name, flag, DisplayType.BOOLEAN)))
        .ToArray();
}

public partial class DescribeSObjectResult
{
    public bool isUndeletable() => OrgACompat.Allows(name, OrgACompat.O.Undeletable) && isDeletable();
    public bool isMergeable() => !Wide16CDescribe.IsDeclared(name) && OrgACompat.Allows(name, OrgACompat.O.Mergeable) && isDeletable();
}
