@IsTest
private class CoverageWide4ETest {
    class Handler {
        Integer count;
        Handler() { this((List<Account>) Trigger.new, (Map<Id, Account>) Trigger.oldMap); }
        Handler(List<Account> rows, Map<Id, Account> old) { count = rows == null && old == null ? 0 : 1; }
    }

    @IsTest static void languageShapes() {
        System.assertEquals('pong', CoverageWide4EService.ping());
        System.assertEquals(0, new Handler().count);
        Date day = Date.newInstance(2026, 3, 4);
        Datetime midnight = Datetime.newInstanceGmt(2026, 3, 4, 0, 0, 0);
        System.assertEquals(midnight, day);
        System.assertEquals(day, midnight);
        System.assertNotEquals(midnight.addHours(1), day);
    }

    @IsTest static void standardPicklists() {
        System.assertEquals('Conference', Campaign.Type.getDescribe().getPicklistValues()[0].getValue());
        List<Schema.PicklistEntry> statuses = Asset.Status.getDescribe().getPicklistValues();
        System.assertEquals(2, statuses.size());
        System.assert(statuses[0].isDefaultValue());
        System.assertEquals('On the way', statuses[1].getLabel());
    }

    @IsTest static void setupRows() {
        System.assertEquals(1, [SELECT COUNT() FROM Profile WHERE Name = 'Cov.Profile']);
        PermissionSet ps = new PermissionSet(Name = 'Wide4E', Label = 'Wide4E');
        insert ps;
        insert new PermissionSetAssignment(AssigneeId = UserInfo.getUserId(), PermissionSetId = ps.Id);
        System.assertEquals(1, [SELECT COUNT() FROM PermissionSetAssignment WHERE PermissionSetId = :ps.Id AND IsActive = true]);
        Flow.Interview f = Flow.Interview.createInterview('Cov_Queue_Lookup', new Map<String, Object>());
        f.start();
        System.assertEquals('Cov Queue', f.getVariableValue('found'));
    }

    @IsTest static void malformedQuery() {
        Boolean caught = false;
        try { Database.query('SELECT Id FROM Account WHERE ( LIMIT 5'); }
        catch (QueryException e) { caught = true; }
        System.assert(caught);
        caught = false;
        try { Database.query('SELECT Id FROM Account FOR UPDATE LIMIT 5'); }
        catch (QueryException e) { caught = true; }
        System.assert(caught);
    }

    @IsTest static void principalAccess() {
        List<SetupEntityAccess> rows = [SELECT SetupEntityId FROM SetupEntityAccess WHERE SetupEntityType = 'ExternalCredentialParameter' AND Parent.Name = 'Coverage_Vault_Admin'];
        System.assertEquals(1, rows.size());
        System.assertNotEquals(null, rows[0].SetupEntityId);
    }
    @IsTest static void unaliasedFormat() {
        Account a = new Account(Name = 'Fmt', NumberOfEmployees = 1200);
        insert a;
        Date closing = Date.newInstance(2026, 8, 5);
        Opportunity o = new Opportunity(Name = 'Fmt', StageName = 'Prospecting', CloseDate = closing, AccountId = a.Id);
        insert o;
        SObject row = Database.query('SELECT FORMAT(CloseDate), FORMAT(Account.NumberOfEmployees) FROM Opportunity WHERE Id = \'' + o.Id + '\'');
        System.assertEquals(closing.format(), row.get('CloseDate'));
        System.assertEquals('1,200', row.getSObject('Account').get('NumberOfEmployees'));
        System.assertEquals(1200, [SELECT NumberOfEmployees FROM Account WHERE Id = :a.Id].NumberOfEmployees);
    }
    @IsTest static void standardIdLookup() {
        System.assert(Contact.Email.getDescribe().isIdLookup());
        System.assert(User.Username.getDescribe().isIdLookup());
        System.assert(!Contact.Phone.getDescribe().isIdLookup());
    }

    @IsTest static void dmlOptionsDefaultToPartialSuccess() {
        Assert.isNull(new Database.DMLOptions().optAllOrNone);
        Contact c = new Contact(LastName = 'Opt');
        insert c;
        List<Database.SaveResult> results = Database.update(new List<Contact>{ new Contact(Id = c.Id, FirstName = 'A'), new Contact(LastName = 'Missing') }, new Database.DMLOptions());
        System.assert(results[0].isSuccess());
        System.assert(!results[1].isSuccess());
    }
    @IsTest static void recordAccessInsideRunAs() {
        User u = new User(LastName = 'w4e', Alias = 'w4e', Email = 'w4e@example.com', Username = 'w4e.access@example.com',
            TimeZoneSidKey = 'GMT', LocaleSidKey = 'en_US', EmailEncodingKey = 'UTF-8', LanguageLocaleKey = 'en_US',
            ProfileId = [SELECT Id FROM Profile WHERE Name = 'Standard User'].Id);
        System.runAs(new User(Id = UserInfo.getUserId())) { insert u; }
        Product2 p = new Product2(Name = 'P');
        insert p;
        Account a = new Account(Name = 'Gone');
        insert a;
        System.runAs(u) {
            UserRecordAccess access = [SELECT RecordId, HasReadAccess, HasEditAccess FROM UserRecordAccess WHERE UserId = :u.Id AND RecordId = :p.Id];
            System.assert(access.HasReadAccess);
            System.assert(!access.HasEditAccess);
        }
        System.assert([SELECT RecordId, HasEditAccess FROM UserRecordAccess WHERE UserId = :UserInfo.getUserId() AND RecordId = :a.Id].HasEditAccess);
        delete a;
        System.assertEquals(0, [SELECT RecordId FROM UserRecordAccess WHERE UserId = :UserInfo.getUserId() AND RecordId = :a.Id AND HasEditAccess = true].size());
    }
    @IsTest static void invalidEmailField() {
        List<Database.SaveResult> results = Database.insert(new List<CoverageDescribe__c>{
            new CoverageDescribe__c(Name = 'Gadget', Title__c = 'a', Contact__c = 'a@example.com'),
            new CoverageDescribe__c(Name = 'Gadget', Title__c = 'b', Contact__c = 'not-an-email') }, false);
        System.assert(results[0].isSuccess());
        System.assertEquals(StatusCode.INVALID_EMAIL_ADDRESS, results[1].getErrors()[0].getStatusCode());
    }
    @IsTest static void groupAggregatesSetupAccess() {
        Id member = [SELECT Id FROM PermissionSet WHERE Name = 'Coverage_Vault_Admin'].Id;
        Integer expected = [SELECT COUNT() FROM SetupEntityAccess WHERE ParentId = :member];
        PermissionSetGroup g = new PermissionSetGroup(DeveloperName = 'W4EGroup', MasterLabel = 'W4E Group');
        insert g;
        insert new PermissionSetGroupComponent(PermissionSetGroupId = g.Id, PermissionSetId = member);
        Test.calculatePermissionSetGroup(g.Id);
        Test.calculatePermissionSetGroup(g.Id);
        System.assert(expected > 0);
        System.assertEquals(expected, [SELECT COUNT() FROM SetupEntityAccess WHERE Parent.PermissionSetGroupId = :g.Id]);
    }
    @IsTest static void partialDeleteSkipsUnknownIds() {
        Account a = new Account(Name = 'Known');
        insert a;
        List<Database.DeleteResult> results = Database.delete(new List<Id>{ '001000000009999', a.Id }, false);
        System.assert(!results[0].isSuccess());
        System.assert(results[1].isSuccess());
        System.assertEquals(0, [SELECT COUNT() FROM Account]);
    }}
