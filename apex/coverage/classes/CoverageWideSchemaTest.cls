@IsTest
private class CoverageWideSchemaTest {
    @IsTest
    static void describesAddedObjects() {
        Period p = new Period(Type = 'Year', Number = 1, StartDate = Date.today());
        Assert.areEqual(1, p.Number);
        Assert.areEqual('026', Period.SObjectType.getDescribe().getKeyPrefix());
        UserPermissionAccess access = new UserPermissionAccess(PermissionsViewSetup = true);
        Assert.isTrue(access.PermissionsViewSetup);
        Assert.areEqual(0, [SELECT Id, PermissionsViewSetup FROM UserPermissionAccess].size());
        Account a = new Account(Name = 'x', PersonEmail = 'a@example.com');
        Assert.areEqual('a@example.com', a.personEmail);
        Assert.isNull(a.PersonContactId);
        AuthProvider provider = new AuthProvider(DeveloperName = 'Dev', FriendlyName = 'Dev');
        Assert.areEqual('Dev', provider.FriendlyName);
    }

    @IsTest
    static void storesWorkOrderLines() {
        WorkOrder wo = new WorkOrder(Subject = 'Fix', Priority = 'High');
        insert wo;
        insert new WorkOrderLineItem(WorkOrderId = wo.Id, Subject = 'Line');
        WorkOrder q = [SELECT Id, (SELECT Subject FROM WorkOrderLineItems) FROM WorkOrder WHERE Id = :wo.Id];
        Assert.areEqual('Line', q.WorkOrderLineItems[0].Subject);
    }
}
