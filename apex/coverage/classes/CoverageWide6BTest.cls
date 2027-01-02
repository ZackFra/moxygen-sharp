@IsTest
private class CoverageWide6BTest {
    class Job implements Database.Batchable<SObject> {
        public Iterable<SObject> start(Database.BatchableContext bc) { return [SELECT Id FROM Contact WHERE LastName = 'w6b']; }
        public void execute(Database.BatchableContext bc, List<SObject> scope) { ran = scope.size(); }
        public void finish(Database.BatchableContext bc) {}
    }
    static Integer ran = 0;
    static Runner runner = new Runner();
    class Runner { Integer go() { return 4; } }
    class Caller { Integer call() { return Runner?.go(); } }
    class Sched implements Schedulable { public void execute(SchedulableContext c) {} }
    class Holder { public Comparable held; }

    class Ranked {
        Integer order = 2;
        String missing;
        public String Id = 'k';
        Boolean below(Ranked other) { return this.order < other.order; }
    }

    public protected static Integer guarded() { return 3 }

    static String label(Ranked r) { return r==null?'':String.valueOf(r.missing)+'.'; }

    @IsTest
    static void syntax() {
        System.assertEquals('null.', label(new Ranked()));
        Integer a = 1, out = 2;
        System.assert(a <> out);
        System.assertEquals('a<>b', 'a<>b');
        System.assertEquals(3, 'a\u2028b'.length());
        System.assertEquals(8232, 'a\u2028b'.charAt(1));
        System.assertEquals(3, guarded());
        System.assertEquals(4, new Caller().call());
        Ranked r = new Ranked();
        r.order = 5;
        System.assert(new Ranked().below(r));
        System.assert(JSON.serialize(r).contains('"Id"'));
    }

    @IsTest
    static void errors() {
        Map<String, Object> m = new Map<String, Object>();
        m.put('a', m);
        String msg;
        try { JSON.serialize(m); } catch (JSONException e) { msg = e.getMessage(); }
        System.assert(msg.contains('Cycle detected'));
        msg = null;
        try { JSON.deserialize('{"held":{}}', Holder.class); } catch (TypeException e) { msg = e.getMessage(); }
        System.assert(msg.contains('Cannot deserialize JSON as abstract type'));
        Id cron = System.schedule('w6b', '0 0 0 1 1 ? 2099', new Sched());
        System.assertNotEquals(null, [SELECT CreatedDate FROM CronTrigger WHERE Id = :cron].CreatedDate);
        msg = null;
        try { System.schedule('w6b', '0 0 0 1 1 ? 2099', new Sched()); } catch (AsyncException e) { msg = e.getMessage(); }
        System.assertNotEquals(null, msg);
        System.abortJob(cron);
        System.assertEquals(1, [SELECT COUNT() FROM PermissionSetAssignment WHERE AssigneeId = :UserInfo.getUserId() AND PermissionSet.IsOwnedByProfile = true]);
    }

    @IsTest
    static void dates() {
        Datetime d = Datetime.newInstanceGmt(2026, 1, 10, 0, 0, 0);
        System.assertEquals(d.addDays(-1), d - 1);
        System.assertEquals(d.addDays(2), d + 2);
        System.assertEquals(d.addHours(12), d + 0.5);
    }

    @IsTest
    static void platform() {
        Messaging.Email mail = new Messaging.SingleEmailMessage();
        mail.setSubject('hi');
        System.assertEquals('hi', mail.getSubject());
        Messaging.SingleEmailMessage single = new Messaging.SingleEmailMessage();
        single.setHTMLBody('<b>x</b>');
        System.assertEquals('<b>x</b>', single.getHTMLBody());
        System.assertEquals(false, Account.SObjectType.getDescribe().getHasSubtypes());
        System.assertEquals(Account.SObjectType, Account.SObjectType.getDescribe().SObjectType);
        System.assertEquals('SobjectType', ObjectPermissions.SobjectType.getDescribe().getName());
        System.Domain d = System.DomainParser.parse('acme--uat.my.salesforce.com');
        System.assertEquals('acme', d.getMyDomainName());
        System.assertEquals('uat', d.getSandboxName());
        System.assertEquals(System.DomainType.ORG_MY_DOMAIN, d.getDomainType());
        System.assertNotEquals(null, DomainParser.parse(Url.getOrgDomainUrl()).getMyDomainName());
    }

    @IsTest
    static void data() {
        System.assertEquals(1, [SELECT COUNT() FROM Profile WHERE Name = 'Standard Platform User']);
        UserRole role = new UserRole(Name = 'W6B Role', DeveloperName = 'W6B_Role');
        insert role;
        System.assertEquals(1, [SELECT COUNT() FROM Group WHERE RelatedId = :role.Id AND Type = 'Role']);
        System.assertEquals(0, [SELECT Id, LinkedBotVersionId FROM GenAiPlannerDefinition].size());
    }

    @IsTest
    static void idRanges() {
        List<Wide5B__c> recs = new List<Wide5B__c>{ new Wide5B__c(Name = 'a'), new Wide5B__c(Name = 'b'), new Wide5B__c(Name = 'c') };
        insert recs;
        Id mid = recs[1].Id;
        System.assertEquals(recs[2].Id, [SELECT Id FROM Wide5B__c WHERE Id > :mid].Id);
        System.assertEquals(2, [SELECT COUNT() FROM Wide5B__c WHERE Id <= :mid]);
    }

    @IsTest
    static void batches() {
        insert new Contact(LastName = 'w6b');
        Job job = new Job();
        Integer n = 0;
        for (SObject s : job.start(null)) n++;
        System.assertEquals(1, n);
        Object o = job;
        Database.Batchable<Object> b = (Database.Batchable<Object>) o;
        Test.startTest();
        Database.executeBatch(b);
        Test.stopTest();
        System.assertEquals(1, ran);
    }
}
