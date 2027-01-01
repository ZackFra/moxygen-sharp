@IsTest
private class CoverageRuntimeDatabaseTest {
    @IsTest
    static void emptyRecycleBinPurgesDeletedRecords() {
        Account acct = new Account(Name = 'Gone');
        insert acct;
        Contact child = new Contact(LastName = 'Child', AccountId = acct.Id);
        insert child;
        Account kept = new Account(Name = 'Kept');
        insert kept;
        delete acct;

        List<Database.EmptyRecycleBinResult> results = Database.emptyRecycleBin(new List<Id>{ acct.Id, kept.Id });
        Assert.isTrue(results[0].isSuccess(), 'purged');
        Assert.areEqual(acct.Id, results[0].getId(), 'purged id');
        Assert.isFalse(results[1].isSuccess(), 'live record is not in the bin');
        Assert.areEqual(1, results[1].getErrors().size(), 'error');

        Assert.areEqual(0, [SELECT Id FROM Account WHERE Id = :acct.Id].size(), 'account gone');
        Assert.areEqual(1, [SELECT Id FROM Account WHERE Id = :acct.Id ALL ROWS].size(), 'still readable through ALL ROWS');
        Assert.areEqual(1, [SELECT Id FROM Contact WHERE Id = :child.Id ALL ROWS].size(), 'cascaded child readable');
        Assert.isFalse(Database.undelete(acct.Id, false).isSuccess(), 'cannot undelete');
        Assert.isFalse(Database.undelete(child.Id, false).isSuccess(), 'cannot undelete child');
        Assert.isFalse(Database.emptyRecycleBin(acct.Id).isSuccess(), 'already emptied');
        Assert.areEqual(1, [SELECT Id FROM Account WHERE Id = :kept.Id].size(), 'kept');

        delete kept;
        Database.EmptyRecycleBinResult single = Database.emptyRecycleBin(kept);
        Assert.isTrue(single.isSuccess(), 'single purge');
    }

    @IsTest
    static void accessLevelOverloads() {
        List<Account> rows = new List<Account>{ new Account(Name = 'A'), new Account(Name = 'B') };
        Database.insert(rows, AccessLevel.SYSTEM_MODE);
        Database.DMLOptions options = new Database.DMLOptions();
        Database.update(rows, options, AccessLevel.USER_MODE);
        Database.upsert(rows, AccessLevel.USER_MODE);
        List<Database.DeleteResult> deleted = Database.delete(rows, false, AccessLevel.USER_MODE);
        Assert.isTrue(deleted[1].isSuccess(), 'deleted');
        Assert.isTrue(Database.undelete(rows[0]).isSuccess(), 'undelete record');
        Assert.isTrue(Database.undelete(rows[1].Id).isSuccess(), 'undelete id');
        Assert.areEqual(2, [SELECT COUNT() FROM Account], 'restored');
        Database.delete(new List<Id>{ rows[0].Id, rows[1].Id });
        Assert.areEqual(0, [SELECT COUNT() FROM Account], 'deleted by id');
    }

    @IsTest
    static void cursorsAndLimits() {
        insert new List<Account>{ new Account(Name = 'A'), new Account(Name = 'B'), new Account(Name = 'C') };
        Test.startTest();
        Database.Cursor cursor = Database.getCursorWithBinds('SELECT Id, Name FROM Account WHERE Name != :skip ORDER BY Name', new Map<String, Object>{ 'skip' => 'Z' }, AccessLevel.SYSTEM_MODE);
        Assert.areEqual(3, cursor.getNumRecords(), 'cursor size');
        List<SObject> page = cursor.fetch(1, 2);
        Assert.areEqual(2, page.size(), 'fetched');
        Assert.areEqual(1, Limits.getApexCursors(), 'cursors');
        Assert.areEqual(3, Limits.getApexCursorRows(), 'cursor rows');
        Assert.areEqual(1, Limits.getFetchCallsOnApexCursor(), 'fetches');
        Assert.areEqual(100, Limits.getLimitFetchCallsOnApexCursor(), 'fetch limit');

        Database.PaginationCursor pages = Database.getPaginationCursor('SELECT Id FROM Account');
        Database.CursorFetchResult first = pages.fetchPage(0, 2);
        Assert.isFalse(first.isDone(), 'more');
        Assert.isTrue(pages.fetchPage(first.getNextIndex(), 2).isDone(), 'done');
        Assert.areEqual(1, Limits.getApexPaginationCursors(), 'pagination cursors');

        List<AggregateResult> agg = [SELECT COUNT(Id) total FROM Account];
        List<Account> withChildren = [SELECT Id, (SELECT Id FROM Contacts) FROM Account];
        Assert.areEqual(1, Limits.getAggregateQueries(), 'aggregates');
        Database.getQueryLocator('SELECT Id FROM Account').iterator();
        Assert.areEqual(3, Limits.getQueryLocatorRows(), 'locator rows');
        EventBus.publish(new CoverageEvent__e(Message__c = 'hi'));
        Assert.areEqual(1, Limits.getPublishImmediateDML(), 'immediate dml');
        Assert.areEqual(150, Limits.getLimitPublishImmediateDML(), 'immediate limit');
        Assert.areEqual(10, Limits.getLimitMobilePushApexCalls(), 'push limit');
        Test.stopTest();
    }

    @IsTest
    static void leadConvertIntoExistingRecords() {
        Account acct = new Account(Name = 'Existing');
        insert acct;
        Lead prospect = new Lead(LastName = 'Ng', Company = 'Other');
        insert prospect;
        Database.LeadConvert request = new Database.LeadConvert();
        request.setLeadId(prospect.Id);
        request.setConvertedStatus('Closed - Converted');
        request.setAccountId(acct.Id);
        request.setOpportunityName('Big deal');
        Assert.areEqual(acct.Id, request.getAccountId(), 'account getter');
        Database.LeadConvertResult result = Database.convertLead(request, true);
        Assert.areEqual(acct.Id, result.getAccountId(), 'existing account');
        Assert.areEqual(0, result.getErrors().size(), 'no errors');
        Assert.areEqual('Big deal', [SELECT Name FROM Opportunity WHERE Id = :result.getOpportunityId()].Name, 'opportunity name');
    }

    @IsTest
    static void userInfoAndOrgLimits() {
        Assert.areEqual(UserInfo.getUserName(), UserInfo.getUsername(), 'username alias');
        Assert.areEqual('America/Los_Angeles', UserInfo.getTimeZone().getId(), 'time zone alias');
        OrgLimit email = OrgLimits.getMap().get('SingleEmail');
        Assert.areEqual('SingleEmail', email.getName(), 'limit name');
        Assert.isTrue(email.getValue() < email.getLimit(), 'limit usage');
        Assert.isTrue(OrgLimits.getAll().size() > 0, 'all limits');
    }

    @IsTest
    static void permissionSetGroupGrantsMemberPermissions() {
        CustomPermission permission = [SELECT Id FROM CustomPermission WHERE DeveloperName = 'CoverageAccess'];
        PermissionSet member = new PermissionSet(Name = 'Member', Label = 'Member');
        insert member;
        insert new SetupEntityAccess(ParentId = member.Id, SetupEntityId = permission.Id);
        PermissionSetGroup psg = new PermissionSetGroup(DeveloperName = 'Bundle', MasterLabel = 'Bundle');
        insert psg;
        insert new PermissionSetGroupComponent(PermissionSetGroupId = psg.Id, PermissionSetId = member.Id);
        Test.calculatePermissionSetGroup(psg.Id);
        Assert.areEqual('Updated', [SELECT Status FROM PermissionSetGroup WHERE Id = :psg.Id].Status, 'calculated');
        insert new PermissionSetAssignment(PermissionSetGroupId = psg.Id, AssigneeId = UserInfo.getUserId());
        Assert.isTrue(FeatureManagement.checkPermission('CoverageAccess'), 'granted through group');
    }
}
