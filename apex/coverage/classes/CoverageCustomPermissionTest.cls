@IsTest
private class CoverageCustomPermissionTest {
    @IsTest
    static void setupEntityAccessAssignsCustomPermission() {
        Assert.areEqual(false, FeatureManagement.checkPermission('CoverageAccess'), 'unassigned custom permission is false');
        Assert.areEqual(false, FeatureManagement.checkPermission('CoverageMissing'), 'missing custom permission stays false');

        CustomPermission permission = [
            SELECT Id, DeveloperName, MasterLabel, Label
            FROM CustomPermission
            WHERE DeveloperName = 'CoverageAccess'
            LIMIT 1
        ];
        Assert.areEqual('CoverageAccess', permission.DeveloperName, 'custom permission developer name');
        Assert.areEqual('Coverage Access', permission.MasterLabel, 'custom permission master label');
        Assert.areEqual('Coverage Access', permission.Label, 'custom permission label');
        Assert.areEqual('CustomPermission', CustomPermission.SObjectType.getDescribe().getName(), 'custom permission describe');
        Assert.areEqual('DeveloperName', CustomPermission.DeveloperName.getDescribe().getName(), 'developer name token');

        PermissionSet permissionSet = new PermissionSet(Name = 'CoverageAccess', Label = 'Coverage Access');
        insert permissionSet;
        CustomPermission assignedPermission = [SELECT Id FROM CustomPermission WHERE DeveloperName = 'CoverageAccess'];
        insert new SetupEntityAccess(ParentId = permissionSet.Id, SetupEntityId = assignedPermission.Id);
        insert new PermissionSetAssignment(AssigneeId = UserInfo.getUserId(), PermissionSetId = permissionSet.Id);

        List<SetupEntityAccess> accesses = [
            SELECT ParentId, SetupEntityId
            FROM SetupEntityAccess
            WHERE ParentId = :permissionSet.Id
        ];
        Assert.areEqual(1, accesses.size(), 'setup entity access row');
        Assert.areEqual(permissionSet.Id, accesses[0].ParentId, 'setup entity access parent');
        Assert.areEqual(assignedPermission.Id, accesses[0].SetupEntityId, 'setup entity access custom permission');
        Assert.areEqual('SetupEntityAccess', SetupEntityAccess.SObjectType.getDescribe().getName(), 'setup entity access describe');

        Assert.areEqual(true, FeatureManagement.checkPermission('CoverageAccess'), 'assigned custom permission is true');
        Assert.areEqual(true, FeatureManagement.checkPermission('coverageaccess'), 'permission names match case-insensitively');
        Assert.areEqual(false, FeatureManagement.checkPermission('CoverageMissing'), 'unassigned permission stays false');

        CoverageFormula__c record = new CoverageFormula__c();
        record.Name = 'PermissionAccess';
        insert record;
        CoverageFormula__c found = [
            SELECT PermissionAssigned__c, LowerPermissionAssigned__c, PermissionMissing__c
            FROM CoverageFormula__c
            WHERE Id = :record.Id
        ];
        Assert.areEqual(true, found.PermissionAssigned__c, 'formula permission is true after setup entity access');
        Assert.areEqual(true, found.LowerPermissionAssigned__c, 'lowercase formula permission is true after setup entity access');
        Assert.areEqual(false, found.PermissionMissing__c, 'missing formula permission stays false');
        Assert.areEqual(true, found.get('PermissionAssigned__c'), 'dynamic formula permission read after setup entity access');
    }
}
