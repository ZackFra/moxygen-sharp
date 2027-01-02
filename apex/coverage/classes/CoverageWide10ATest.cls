@IsTest
private class CoverageWide10ATest {
    static User makeUser() {
        User u = new User(LastName = 'W10', Alias = 'w10a', Email = 'w10a@example.com', Username = 'w10a@example.com',
            TimeZoneSidKey = 'GMT', LocaleSidKey = 'en_US', EmailEncodingKey = 'UTF-8', LanguageLocaleKey = 'en_US',
            ProfileId = [SELECT Id FROM Profile WHERE Name = 'Minimum Access - Salesforce'].Id);
        insert u;
        return u;
    }

    static String accountCast(Object value) {
        try {
            Map<Id, Account> m = (Map<Id, Account>) value;
            return 'ok';
        } catch (TypeException e) {
            return e.getMessage();
        }
    }

    static String listCast(Object value) {
        try {
            List<String> l = (List<String>) value;
            return 'ok';
        } catch (TypeException e) {
            return e.getMessage();
        }
    }

    @IsTest
    static void declaredCollectionsKeepTheirType() {
        String refused = 'Invalid conversion from runtime type Map<Id,SObject> to Map<Id,Account>';
        Assert.areEqual(refused, accountCast(new Map<Id, SObject>()));
        Assert.areEqual(refused, accountCast(new Map<Id, SObject>{ '001000000000001AAA' => new Account() }));
        Assert.areEqual(refused, accountCast(new Map<Id, SObject>(new List<Account>())));
        Assert.areEqual(refused, accountCast(new Map<Id, SObject>().clone()));
        Assert.areEqual(refused, accountCast(Type.forName('Map<Id,SObject>').newInstance()));
        Assert.areEqual(refused, accountCast(JSON.deserialize('{}', Map<Id, SObject>.class)));
        Assert.areEqual('Invalid conversion from runtime type Map<String,Account> to Map<Id,Account>', accountCast(new Map<String, Account>()));
        Assert.areEqual('ok', accountCast(new Map<Id, Account>()));

        String loose = 'Invalid conversion from runtime type List<ANY> to List<String>';
        Assert.areEqual(loose, listCast(new List<Object>()));
        Assert.areEqual(loose, listCast(new Map<String, Object>().values()));
        Assert.areEqual(loose, listCast(JSON.deserializeUntyped('["a"]')));
        Assert.areEqual('ok', listCast(new List<Id>()));

        Object decimals = new List<Decimal>();
        try {
            List<Integer> narrowed = (List<Integer>) decimals;
            Assert.fail('Narrowing should fail');
        } catch (TypeException e) {
            Assert.areEqual('Invalid conversion from runtime type List<Decimal> to List<Integer>', e.getMessage());
        }
        Object rows = new List<SObject>();
        Assert.areEqual(0, ((List<Account>) rows).size());
    }

    @IsTest
    static void mapSObjectType() {
        Assert.areEqual(Account.SObjectType, new Map<Id, Account>().getSObjectType());
        Map<Id, SObject> widened = new Map<Id, Contact>();
        Assert.areEqual(Contact.SObjectType, widened.getSObjectType());
        try {
            new Map<Id, SObject>().getSObjectType();
            Assert.fail('Generic maps have no type');
        } catch (TypeException e) {
            Assert.areEqual('Operation only applies to concrete SObject value map types: SObject', e.getMessage());
        }
    }

    @IsTest
    static void nullBulkArguments() {
        List<String> noList;
        Set<String> noSet;
        Map<String, String> noMap;
        List<String> seen = new List<String>();
        try { new List<String>().addAll(noList); } catch (NullPointerException e) { seen.add(e.getMessage()); }
        try { new Set<String>().addAll(noSet); } catch (NullPointerException e) { seen.add(e.getMessage()); }
        try { new Set<String>().removeAll(noList); } catch (NullPointerException e) { seen.add(e.getMessage()); }
        try { new Set<String>().retainAll(noSet); } catch (NullPointerException e) { seen.add(e.getMessage()); }
        try { new Set<String>().containsAll(noSet); } catch (NullPointerException e) { seen.add(e.getMessage()); }
        try { new Map<String, String>().putAll(noMap); } catch (NullPointerException e) { seen.add(e.getMessage()); }
        try { new Map<String, String>(noMap); } catch (NullPointerException e) { seen.add(e.getMessage()); }
        Assert.areEqual(7, seen.size());
        Assert.areEqual('Attempt to de-reference a null object', seen[0]);
        Assert.areEqual('Argument 1 cannot be null', seen[1]);
        Assert.areEqual('Argument 1 cannot be null', seen[5]);
        Assert.areEqual('Attempt to de-reference a null object', seen[6]);
    }

    @IsTest
    static void boxedIdentityAndCasts() {
        Object one = 1;
        Object other = 1;
        Object yes = true;
        Object text = 'true';
        Object day = Date.today();
        Object sameDay = day;
        Object otherDay = Date.today();
        Assert.isFalse(one === other);
        Assert.isTrue(one !== one);
        Assert.isFalse(yes === yes);
        Assert.isTrue(text === text);
        Assert.isTrue(day === sameDay);
        Assert.isFalse(day === otherDay);
        try {
            Boolean b = (Boolean) one;
            Assert.fail('Cast should fail');
        } catch (TypeException e) {
            Assert.areEqual('Invalid conversion from runtime type Integer to Boolean', e.getMessage());
        }
        try {
            Integer i = (Integer) yes;
            Assert.fail('Cast should fail');
        } catch (TypeException e) {
            Assert.areEqual('Invalid conversion from runtime type Boolean to Integer', e.getMessage());
        }
    }

    @IsTest
    static void unknownIdsInDml() {
        Id missing = '001000000000001';
        Database.DeleteResult d = Database.delete(missing, false, AccessLevel.SYSTEM_MODE);
        Assert.areEqual(StatusCode.INVALID_CROSS_REFERENCE_KEY, d.getErrors()[0].getStatusCode());
        Assert.areEqual(missing, d.getId());
        Database.UndeleteResult u = Database.undelete(missing, false, AccessLevel.SYSTEM_MODE);
        Assert.areEqual(StatusCode.UNDELETE_FAILED, u.getErrors()[0].getStatusCode());
        Assert.areEqual(missing, u.getId());
        Account a = new Account(Name = 'Kept');
        insert a;
        List<Database.DeleteResult> both = Database.delete(new List<Id>{ missing, a.Id }, false, AccessLevel.USER_MODE);
        Assert.isFalse(both[0].isSuccess());
        Assert.isTrue(both[1].isSuccess());
        try {
            Database.delete(missing);
            Assert.fail('Delete should fail');
        } catch (DmlException e) {
            Assert.areEqual('Delete failed. First exception on row 0; first error: INVALID_CROSS_REFERENCE_KEY, invalid cross reference id: []', e.getMessage());
        }
        try {
            Database.undelete(missing, true, AccessLevel.SYSTEM_MODE);
            Assert.fail('Undelete should fail');
        } catch (DmlException e) {
            Assert.areEqual('Undelete failed. First exception on row 0 with id 001000000000001AAA; first error: UNDELETE_FAILED, Entity is not in the recycle bin: []', e.getMessage());
        }
        UserRecordAccess access = [SELECT RecordId, HasReadAccess, MaxAccessLevel FROM UserRecordAccess WHERE UserId = :UserInfo.getUserId() AND RecordId = :missing];
        Assert.isFalse(access.HasReadAccess);
        Assert.areEqual('None', access.MaxAccessLevel);
    }

    @IsTest
    static void unknownEmailRecipient() {
        Messaging.SingleEmailMessage m = new Messaging.SingleEmailMessage();
        m.setTargetObjectId('003000000000001');
        m.setSubject('s');
        m.setPlainTextBody('b');
        try {
            Messaging.sendEmail(new List<Messaging.SingleEmailMessage>{ m });
            Assert.fail('Send should fail');
        } catch (EmailException e) {
            Assert.areEqual('SendEmail failed. First exception on row 0; first error: INVALID_CROSS_REFERENCE_KEY, invalid cross reference id: [targetObjectId, 003000000000001AAA]', e.getMessage());
        }
    }

    static String refusal(SObject row) {
        Database.SaveResult r = Database.insert(row, false);
        return r.isSuccess() ? 'ok' : r.getErrors()[0].getMessage();
    }

    @IsTest
    static void permissionRowRules() {
        PermissionSet p = new PermissionSet(Name = 'W10A', Label = 'W10A');
        insert p;
        Assert.areEqual('The API name you entered is already in use. Enter a unique API name.', refusal(new PermissionSet(Name = 'W10A', Label = 'Other')));
        Assert.areEqual('You must enable at least one permission.', refusal(new ObjectPermissions(ParentId = p.Id, SobjectType = 'Account', PermissionsCreate = true)));
        Assert.areEqual('Delete permission requires Read and Write permissions', refusal(new ObjectPermissions(ParentId = p.Id, SobjectType = 'Account', PermissionsRead = true, PermissionsDelete = true)));
        Assert.areEqual('ok', refusal(new ObjectPermissions(ParentId = p.Id, SobjectType = 'Account', PermissionsRead = true)));
        Assert.isTrue(refusal(new ObjectPermissions(ParentId = p.Id, SobjectType = 'Account', PermissionsRead = true)).startsWith('Duplicate ObjectPermissions.'));
        Assert.areEqual('Read permission is required for: Account.Industry', refusal(new FieldPermissions(ParentId = p.Id, SobjectType = 'Account', Field = 'Account.Industry', PermissionsEdit = true, PermissionsRead = false)));
        insert new PermissionSetAssignment(AssigneeId = UserInfo.getUserId(), PermissionSetId = p.Id);
        Assert.isTrue(refusal(new PermissionSetAssignment(AssigneeId = UserInfo.getUserId(), PermissionSetId = p.Id)).startsWith('Duplicate PermissionSetAssignment.'));
        try {
            Test.calculatePermissionSetGroup('001000000000001');
            Assert.fail('Bad group Id should fail');
        } catch (StringException e) {
            Assert.areEqual('Invalid permission set group id: 001000000000001', e.getMessage());
        }
    }

    @IsTest
    static void mutingRemovesGroupGrants() {
        User u = makeUser();
        PermissionSet p = new PermissionSet(Name = 'W10A', Label = 'W10A');
        insert p;
        insert new ObjectPermissions(ParentId = p.Id, SobjectType = 'Account', PermissionsRead = true, PermissionsCreate = true, PermissionsEdit = true);
        insert new FieldPermissions(ParentId = p.Id, SobjectType = 'Account', Field = 'Account.Industry', PermissionsRead = true, PermissionsEdit = true);
        PermissionSetGroup g = new PermissionSetGroup(DeveloperName = 'W10G', MasterLabel = 'W10G');
        insert g;
        Assert.areEqual('Updated', [SELECT Status FROM PermissionSetGroup WHERE Id = :g.Id].Status);
        Assert.areEqual(1, [SELECT COUNT() FROM PermissionSet WHERE PermissionSetGroupId = :g.Id]);
        insert new PermissionSetGroupComponent(PermissionSetGroupId = g.Id, PermissionSetId = p.Id);
        Assert.areEqual('Outdated', [SELECT Status FROM PermissionSetGroup WHERE Id = :g.Id].Status);

        MutingPermissionSet m = new MutingPermissionSet(DeveloperName = 'W10M', MasterLabel = 'W10M');
        try {
            m.put('PermissionSetGroupId', g.Id);
            Assert.fail('Unknown field should fail');
        } catch (SObjectException e) {
            Assert.areEqual('Invalid field PermissionSetGroupId for MutingPermissionSet', e.getMessage());
        }
        insert m;
        Assert.areEqual('To mute Delete, first mute Modify All Records.', refusal(new ObjectPermissions(ParentId = m.Id, SobjectType = 'Account', PermissionsDelete = true)));
        insert new ObjectPermissions(ParentId = m.Id, SobjectType = 'Account', PermissionsCreate = true);
        insert new FieldPermissions(ParentId = m.Id, SobjectType = 'Account', Field = 'Account.Industry', PermissionsRead = false, PermissionsEdit = true);
        insert new PermissionSetGroupComponent(PermissionSetGroupId = g.Id, PermissionSetId = m.Id);
        Test.calculatePermissionSetGroup(g.Id);
        insert new PermissionSetAssignment(AssigneeId = u.Id, PermissionSetGroupId = g.Id);
        System.runAs(u) {
            DescribeSObjectResult d = Account.SObjectType.getDescribe();
            Assert.isTrue(d.isAccessible());
            Assert.isTrue(d.isUpdateable());
            Assert.isFalse(d.isCreateable());
            Assert.isTrue(Account.Industry.getDescribe().isAccessible());
            Assert.isFalse(Account.Industry.getDescribe().isUpdateable());
        }
        // A direct assignment is outside the muted group.
        insert new PermissionSetAssignment(AssigneeId = u.Id, PermissionSetId = p.Id);
        System.runAs(u) {
            Assert.isTrue(Account.SObjectType.getDescribe().isCreateable());
        }
    }

    @IsTest
    static void deniedMessages() {
        User u = makeUser();
        System.runAs(u) {
            try {
                Database.query('SELECT Id FROM Account', AccessLevel.USER_MODE);
                Assert.fail('Query should fail');
            } catch (QueryException e) {
                Assert.isTrue(e.getMessage().endsWith('for the appropriate names.'));
            }
            try {
                Security.stripInaccessible(AccessType.READABLE, new List<Account>{ new Account(Name = 'a') });
                Assert.fail('Strip should fail');
            } catch (NoAccessException e) {
                Assert.areEqual('No access to entity', e.getMessage());
            }
        }
    }

    public static Thing thing { get; set; }
    public class Thing { }

    @IsTest static void renamedInnerClassIsFoundByName() {
        Type t = Type.forName('CoverageWide10ATest.Thing');
        Assert.isNotNull(t);
        Assert.areEqual('CoverageWide10ATest.Thing', t.getName());
        Assert.areEqual(Thing.class, t);
        Assert.isTrue(t.newInstance() instanceof Thing);
    }

    @IsTest static void castNamesOriginalCollection() {
        Object o = new List<Contact>{ new Contact() };
        List<Object> wide = (List<Object>) o;
        Object x = wide;
        try {
            Datetime d = x instanceof Datetime ? null : (Datetime) x;
            Assert.fail('Cast should fail');
        } catch (TypeException e) {
            Assert.areEqual('Invalid conversion from runtime type List<Contact> to Datetime', e.getMessage());
        }
    }

    @IsTest static void recordAccessFilters() {
        Assert.areEqual(1, [SELECT RecordId, HasReadAccess FROM UserRecordAccess WHERE UserId = :UserInfo.getUserId() AND RecordId = '003000000000001'].size());
        String shortId = '003000000000001';
        Assert.areEqual(1, [SELECT RecordId, HasReadAccess FROM UserRecordAccess WHERE UserId = :UserInfo.getUserId() AND RecordId = :shortId].size());
        List<String> errors = new List<String>();
        try { Database.query('SELECT RecordId, HasReadAccess FROM UserRecordAccess'); } catch (QueryException e) { errors.add(e.getMessage()); }
        try { Database.query('SELECT RecordId, HasReadAccess FROM UserRecordAccess WHERE UserId = \'' + UserInfo.getUserId() + '\''); } catch (QueryException e) { errors.add(e.getMessage()); }
        Assert.areEqual(new List<String>{ 'Where clause must contain UserId = [single ID]', 'Where clause must contain either RecordId = [single ID] or RecordId IN [list of IDs]' }, errors);
    }

    @IsTest static void duplicateAssignmentsInOneInsert() {
        PermissionSet p = new PermissionSet(Name = 'W10B', Label = 'W10B');
        insert p;
        List<Database.SaveResult> r = Database.insert(new List<PermissionSetAssignment>{
            new PermissionSetAssignment(AssigneeId = UserInfo.getUserId(), PermissionSetId = p.Id),
            new PermissionSetAssignment(AssigneeId = UserInfo.getUserId(), PermissionSetId = p.Id) }, false);
        Assert.isFalse(r[0].isSuccess());
        Assert.isFalse(r[1].isSuccess());
    }
}
