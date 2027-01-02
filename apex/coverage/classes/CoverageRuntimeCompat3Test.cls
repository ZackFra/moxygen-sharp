@IsTest
private class CoverageRuntimeCompat3Test {
    static Integer seen = 0;

    public class Overloaded implements Database.Batchable<SObject> {
        public Iterable<SObject> start(Database.BatchableContext context) { return new List<Account>{ new Account(Name = 'a') }; }
        public void execute(Database.BatchableContext context, List<Account> scope) { execute(context, (List<SObject>) scope); }
        public void execute(Database.BatchableContext context, List<SObject> scope) { seen += scope.size(); }
        public void finish(Database.BatchableContext context) { }
    }

    @IsTest
    static void describeLengths() {
        Assert.areEqual(18, Account.Id.getDescribe().getLength());
        Assert.areEqual(18, Contact.AccountId.getDescribe().getLength());
        Assert.areEqual(255, Account.Type.getDescribe().getLength());
        Assert.areEqual(40, Account.Phone.getDescribe().getLength());
        Assert.isTrue(CoverageEvent__e.SObjectType.getDescribe().fields.getMap().containsKey('EventUuid'));
        Assert.isFalse(Schema.getGlobalDescribe().containsKey('Key__c'));
        Assert.areEqual(40, Schema.CoverageNode__c.Key__c.getDescribe().getLength());
    }

    @IsTest
    static void loggingLevels() {
        Assert.areEqual(0, LoggingLevel.NONE.ordinal());
        Assert.areEqual(6, LoggingLevel.INFO.ordinal());
        Assert.areEqual(8, LoggingLevel.ERROR.ordinal());
    }

    static String flag(Boolean value) { return '{"a":' + value + '}'; }

    @IsTest
    static void jsonDetails() {
        Assert.areEqual('{"a":true}', flag(true));
        Assert.isTrue(JSON.serialize(new User(Id = UserInfo.getUserId())).contains('/sobjects/User/'));
        Boolean failed = false;
        try { JSON.serialize(new Map<String, Object>{ null => 1 }); } catch (JSONException e) { failed = true; }
        Assert.isTrue(failed);
    }

    @IsTest
    static void setupRecords() {
        update new User(Id = UserInfo.getUserId(), Email = 'changed@example.com');
        Assert.areEqual('changed@example.com', [SELECT Email FROM User WHERE Id = :UserInfo.getUserId()].Email);
        Organization org = [SELECT CreatedDate, CreatedBy.Username, IsSandbox, InstanceName FROM Organization LIMIT 1];
        Assert.isNotNull(org.CreatedDate);
        Assert.isNotNull(org.CreatedBy.Username);
        Assert.isNotNull(org.InstanceName);
        Assert.isFalse(org.IsSandbox);
    }

    @IsTest
    static void emptyDmlIsFree() {
        insert new List<Account>();
        update new List<Account>();
        Database.delete(new List<Account>());
        Assert.areEqual(0, Limits.getDmlStatements());
    }

    @IsTest
    static void headerOrder() {
        HttpResponse r = new HttpResponse();
        r.setHeader('someKey', 'a');
        r.setHeader('anotherKey', 'b');
        r.setHeader('Zed', 'c');
        Assert.areEqual('anotherKey,Zed,someKey', String.join(r.getHeaderKeys(), ','));
    }

    @IsTest
    static void illegalAssignment() {
        String message;
        try { new Event().put('StartDateTime', 'abc'); } catch (SObjectException e) { message = e.getMessage(); }
        Assert.areEqual('Illegal assignment from String to Datetime', message);
    }

    @IsTest
    static void overloadedBatch() {
        Test.startTest();
        Database.executeBatch(new Overloaded());
        Test.stopTest();
        Assert.areEqual(1, seen);
    }

    @IsTest
    static void unsetCheckbox() {
        CoverageApproval__c row = new CoverageApproval__c();
        Assert.isFalse(row.Flag__c);
        Assert.isNull(row.get('Flag__c'));
        Assert.isFalse(row.isSet('Flag__c'));
    }

    @IsTest
    static void uuidAndQueryPaths() {
        UUID id = UUID.randomUUID();
        Assert.areEqual('"' + id.toString() + '"', JSON.serialize(id));
        Assert.isFalse(CoverageEvent__e.SObjectType.getDescribe().fields.getMap().get('EventUuid').getDescribe().isCreateable());
        insert new Account(Name = 'a', Industry = 'Banking');
        Account a = Database.query('SELECT toLabel(Industry) FROM Account LIMIT 1');
        Assert.areEqual('Banking', a.Industry);
        CoverageNode__c top = new CoverageNode__c(Key__c = 'top');
        insert top;
        CoverageNode__c mid = new CoverageNode__c(Key__c = 'mid', Up__c = top.Id);
        insert mid;
        insert new CoverageNode__c(Key__c = 'low', Up__c = mid.Id);
        Assert.areEqual(1, [SELECT COUNT() FROM CoverageNode__c WHERE Up__r.Up__r.Key__c = 'top']);
    }

    public class MixedBatch implements Database.Batchable<SObject> {
        public Iterable<SObject> start(Database.BatchableContext context) { return new List<Contact>{ new Contact(LastName = 'a') }; }
        public void execute(Database.BatchableContext context, List<Account> scope) { seen += 100; }
        public void execute(Database.BatchableContext context, List<SObject> scope) { seen += scope.size(); }
        public void finish(Database.BatchableContext context) { }
    }

    static String pick(Object value, String tag) { return 'single'; }
    static String pick(List<Object> value, String tag) { return 'list'; }

    @IsTest
    static void overloadsAndOperators() {
        List<Database.SaveResult> results = new List<Database.SaveResult>();
        Assert.areEqual('list', pick(results, null));
        Assert.areEqual('single', pick('x', null));
        List<String> keys = new List<String>{ 'a' };
        Assert.isTrue(keys != null & keys.isEmpty() == false);
        Assert.isTrue(keys == null | keys.size() == 1);
        Assert.isFalse(keys != null & keys.size() == 2);
        seen = 0;
        Test.startTest();
        Database.executeBatch(new MixedBatch());
        Test.stopTest();
        Assert.areEqual(1, seen);
    }

    @IsTest
    static void idsAndNames() {
        Id a = '001000000000000001';
        Id b = '001000000000000002';
        Assert.isTrue(a != b);
        Map<Id, SObject> rows = new Map<Id, SObject>(new List<Account>{ new Account(Id = a), new Account(Id = b) });
        Assert.areEqual(2, rows.size());
        Id shortId = '001000000000001';
        Id longId = '001000000000001AAA';
        Assert.isTrue(shortId == longId);
        String text = '001000000000001AAA';
        String other = 'someone@example.com';
        Assert.isTrue(text instanceof Id);
        Assert.isFalse(other instanceof Id);
        Assert.areEqual('System.DmlException', DmlException.class.getName());
        Database.SaveResult failed = Database.insert(new Contact(), false);
        Assert.isTrue(JSON.serialize(failed).contains('"fields":["LastName"]'));
        Database.Error parsed = (Database.Error) JSON.deserialize('{"message":"m","fields":["Name"]}', Database.Error.class);
        Assert.areEqual('Name', parsed.getFields()[0]);
    }

    @IsTest
    static void emptyStringFilter() {
        insert new Account(Name = 'a');
        String empty = '';
        Assert.areEqual(1, [SELECT COUNT() FROM Account WHERE Phone = :empty]);
        Assert.areEqual(1, [SELECT COUNT() FROM Account WHERE Phone = '']);
        Assert.areEqual(0, [SELECT COUNT() FROM Account WHERE Phone != '']);
    }

    static SObject first(List<SObject> rows) { return rows[0]; }

    @IsTest
    static void aggregatesAndSettings() {
        insert new Account(Name = 'a');
        List<AggregateResult> rows = [SELECT COUNT(Id) total FROM Account];
        Assert.areEqual(Schema.AggregateResult.SObjectType, first(rows).getSObjectType());
        Map<String, Object> plain = (Map<String, Object>) JSON.deserializeUntyped(JSON.serialize(rows[0]));
        Assert.areEqual(1, plain.get('total'));
        Assert.areEqual(UserInfo.getOrganizationId(), CoverageSetting__c.getOrgDefaults().SetupOwnerId);
    }

    public class Job implements Queueable { public void execute(QueueableContext context) { } }

    @IsTest
    static void jobsDeletesAndReservations() {
        Account a = new Account(Name = 'a');
        insert a;
        List<SObject> queried = [SELECT Id FROM Account];
        Assert.areEqual(Account.SObjectType, queried.getSObjectType());
        List<SObject> built = new List<SObject>{ a };
        Assert.isNull(built.getSObjectType());
        Assert.isNull(new List<SObject>().getSObjectType());
        String word = 'abcdefghijklmno';
        Assert.isFalse(word instanceof Id);

        delete a;
        Database.DeleteResult again = Database.delete(a, false);
        Assert.isFalse(again.isSuccess());
        Assert.areEqual('ENTITY_IS_DELETED', String.valueOf(again.getErrors()[0].getStatusCode()));

        OrgLimit email = OrgLimits.getMap().get('SingleEmail');
        Messaging.reserveSingleEmailCapacity(email.getLimit() - email.getValue());
        Boolean thrown = false;
        try { Messaging.reserveSingleEmailCapacity(1); } catch (HandledException e) { thrown = true; }
        Assert.isTrue(thrown);

        Test.startTest();
        Id jobId = System.enqueueJob(new Job());
        Test.stopTest();
        AsyncApexJob job = [SELECT ApexClass.Name, CreatedBy.Name, MethodName FROM AsyncApexJob WHERE Id = :jobId];
        Assert.areEqual('CoverageRuntimeCompat3Test', job.ApexClass.Name);
        Assert.isNotNull(job.CreatedBy.Name);
        Assert.isNull(job.MethodName);

        Task t = new Task(Subject = 's');
        insert t;
        Task q = [SELECT What.Name FROM Task WHERE Id = :t.Id];
        Assert.isNull(q.What);
    }

    @IsTest
    static void bindsUpdatesAndAudit() {
        Account a = new Account(Name = 'a');
        insert a;
        String text = a.Id;
        Assert.areEqual(text, a.Id);
        Datetime before = Datetime.now().addHours(-1);
        Datetime after = Datetime.now().addHours(1);
        Assert.areEqual(1, [SELECT COUNT() FROM Account WHERE CreatedDate >= :before]);
        Assert.areEqual(0, [SELECT COUNT() FROM Account WHERE CreatedDate >= :after]);
        insert new Contact(LastName = 'c', AccountId = a.Id);
        Contact c = [SELECT Id, Account.Name FROM Contact];
        c.LastName = 'd';
        update c;
        Assert.areEqual('d', [SELECT LastName FROM Contact].LastName);
        ApexClass cls = [SELECT CreatedBy.Username, CreatedDate FROM ApexClass LIMIT 1];
        Assert.isNotNull(cls.CreatedBy.Username);
        Assert.isNotNull(cls.CreatedDate);
    }

    @IsTest
    static void upsertKeepsFieldsAndIdCasts() {
        Account a = new Account(Name = 'a', Phone = '1');
        insert a;
        upsert new Account(Id = a.Id, Name = 'b');
        Account q = [SELECT Name, Phone, OwnerId FROM Account WHERE Id = :a.Id];
        Assert.areEqual('b', q.Name);
        Assert.areEqual('1', q.Phone);
        Assert.isNotNull(q.OwnerId);
        Map<String, Object> args = new Map<String, Object>{ 'id' => a.Id };
        String text = (String) args.get('id');
        Assert.areEqual(String.valueOf(a.Id), text);
        String auto = 'autoproc@' + UserInfo.getOrganizationId();
        User u = [SELECT Id FROM User WHERE Username = :auto AND Profile.Name = NULL];
        Assert.isNotNull(u.Id);
        CoverageNode__c node = new CoverageNode__c(Key__c = 'k');
        insert node;
        Assert.areEqual(node.Id, [SELECT Name FROM CoverageNode__c WHERE Id = :node.Id].Name);
        Assert.isNotNull([SELECT Body FROM ApexTrigger LIMIT 1].Body);
    }

    @SuppressWarnings('PMD.ExcessiveParameterList')
    static Integer countByName(Id wanted) { String q = 'SELECT Id FROM Account WHERE Id = :wanted'; return Database.query(q).size(); }

    @IsTest
    static void annotatedBindsAndTruncation() {
        Account a = new Account(Name = 'a');
        insert a;
        Assert.areEqual(1, countByName(a.Id));
        Database.DMLOptions options = new Database.DMLOptions();
        options.allowFieldTruncation = true;
        CoverageNode__c node = new CoverageNode__c(Key__c = 'k', Name = 'x'.repeat(100));
        node.setOptions(options);
        insert node;
        Assert.areEqual(80, [SELECT Name FROM CoverageNode__c WHERE Id = :node.Id].Name.length());
        Decimal none;
        Integer parsed = Integer.valueOf(none);
        Assert.isNull(parsed);
        parsed = Integer.valueOf('7');
        Assert.areEqual(7, parsed);
        node.Key__c = null;
        Database.UpsertResult result = Database.upsert(node, CoverageNode__c.Key__c, false);
        Assert.isFalse(result.isSuccess());
    }
}
