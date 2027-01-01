@IsTest
private class CoverageDataCompatTest {
    private static String sharedName = 'Beta';

    private class Finder {
        private String wanted;
        public Finder(String wanted) { this.wanted = wanted; }
        public List<SObject> find(String soql) { return Database.query(soql); }
    }

    private static List<Contact> seed() {
        List<Contact> rows = new List<Contact>{
            new Contact(LastName = 'Alpha', Title = 'Eng'),
            new Contact(LastName = 'Beta', Title = 'Eng'),
            new Contact(LastName = 'Gamma', Title = 'Ops')
        };
        insert rows;
        return rows;
    }

    private static Contact load(Id recordId) {
        return [SELECT Id, LastName FROM Contact WHERE Id = :recordId];
    }

    private static AggregateResult totals() {
        return [SELECT COUNT_DISTINCT(Title) n FROM Contact];
    }

    private static Contact loadDynamic(String soql) {
        return Database.query(soql);
    }

    private static Integer countFor(String title, String soql) {
        return Database.countQuery(soql);
    }

    @IsTest
    static void allRowsIncludesDeletedRecords() {
        List<Contact> rows = seed();
        delete rows[0];
        Assert.areEqual(2, [SELECT COUNT() FROM Contact]);
        Assert.areEqual(3, [SELECT COUNT() FROM Contact ALL ROWS]);
        Assert.areEqual(3, [SELECT Id FROM Contact ORDER BY LastName ALL ROWS].size());
        Contact gone = [SELECT IsDeleted FROM Contact WHERE Id = :rows[0].Id ALL ROWS];
        Assert.isTrue(gone.IsDeleted);
        AggregateResult ar = [SELECT COUNT(Id) n FROM Contact ALL ROWS];
        Assert.areEqual(3, ar.get('n'));
    }

    @IsTest
    static void cascadeDeleteAndUndelete() {
        Account parent = new Account(Name = 'Cascade');
        insert parent;
        Contact kid = new Contact(LastName = 'Kid', AccountId = parent.Id);
        Contact early = new Contact(LastName = 'Early', AccountId = parent.Id);
        insert new List<Contact>{kid, early};
        Opportunity deal = new Opportunity(Name = 'Deal', StageName = 'Prospecting', CloseDate = Date.today(), AccountId = parent.Id);
        insert deal;
        OpportunityContactRole role = new OpportunityContactRole(OpportunityId = deal.Id, ContactId = kid.Id);
        insert role;
        delete early;
        delete parent;
        Assert.areEqual(0, [SELECT COUNT() FROM Contact]);
        Assert.areEqual(0, [SELECT COUNT() FROM Opportunity]);
        Assert.areEqual(0, [SELECT COUNT() FROM OpportunityContactRole]);
        undelete parent;
        Assert.areEqual(1, [SELECT COUNT() FROM Contact]);
        Assert.areEqual(1, [SELECT COUNT() FROM Opportunity]);
        Assert.areEqual(1, [SELECT COUNT() FROM OpportunityContactRole]);

        CoverageRollup__c master = new CoverageRollup__c(Name = 'M');
        insert master;
        insert new CoverageRollupLine__c(Name = 'L', Parent__c = master.Id);
        delete master;
        Assert.areEqual(0, [SELECT COUNT() FROM CoverageRollupLine__c]);
        undelete master;
        Assert.areEqual(1, [SELECT COUNT() FROM CoverageRollupLine__c]);
    }

    @IsTest
    static void cloneOverloads() {
        Contact source = seed()[0];
        Contact row = [SELECT Id, LastName, CreatedDate FROM Contact WHERE Id = :source.Id];
        Contact plain = row.clone();
        Assert.isNull(plain.Id);
        Assert.isTrue(plain.isClone());
        Assert.isNull(plain.CreatedDate);
        Assert.areEqual(source.Id, row.clone(true).Id);
        Assert.areEqual(source.Id, row.clone(true, true).Id);
        Assert.isNotNull(row.clone(true, true, true).CreatedDate);

        CoverageTicket__c ticket = new CoverageTicket__c();
        insert ticket;
        ticket = [SELECT Name FROM CoverageTicket__c WHERE Id = :ticket.Id];
        Assert.isNull(ticket.clone().Name);
        Assert.areEqual(ticket.Name, ticket.clone(false, false, false, true).Name);
    }

    @IsTest
    static void compoundNameAndAuditFields() {
        Contact person = new Contact(FirstName = 'Ada', LastName = 'Lovelace');
        insert person;
        Lead lead = new Lead(LastName = 'Solo', Company = 'Co');
        insert lead;
        Assert.areEqual('Solo', [SELECT Name FROM Lead WHERE Id = :lead.Id].Name);
        Contact row = [SELECT Name, CreatedById, CreatedBy.Name, LastModifiedById, SystemModstamp FROM Contact WHERE Name = 'Ada Lovelace'];
        Assert.areEqual(UserInfo.getUserId(), row.CreatedById);
        Assert.areEqual(UserInfo.getUserId(), row.LastModifiedById);
        Assert.isNotNull(row.SystemModstamp);
        Assert.areEqual(UserInfo.getName(), row.CreatedBy.Name);
        update new Contact(Id = person.Id, FirstName = 'Augusta');
        Assert.areEqual('Augusta Lovelace', [SELECT Name FROM Contact WHERE Id = :person.Id].Name);
    }

    @IsTest
    static void mergeStatement() {
        List<Contact> rows = seed();
        Contact master = rows[0];
        Contact second = rows[1];
        Id third = rows[2].Id;
        Case related = new Case(Subject = 'S', ContactId = second.Id);
        insert related;
        merge master second;
        merge master third;
        Assert.areEqual(1, [SELECT COUNT() FROM Contact]);
        Assert.areEqual(master.Id, [SELECT ContactId FROM Case WHERE Id = :related.Id].ContactId);
        List<Contact> more = seed();
        more.remove(0);
        merge master more;
        Assert.areEqual(2, [SELECT COUNT() FROM Contact]);
    }

    @IsTest
    static void requiredStandardFields() {
        Database.SaveResult result = Database.insert(new Opportunity(Name = 'X'), false);
        Assert.isFalse(result.isSuccess());
        Assert.areEqual(StatusCode.REQUIRED_FIELD_MISSING, result.getErrors()[0].getStatusCode());
        Assert.areEqual(2, result.getErrors()[0].getFields().size());
        Boolean hit = false;
        try { insert new Lead(LastName = 'NoCompany'); } catch (DmlException e) {
            hit = true;
            Assert.areEqual(StatusCode.REQUIRED_FIELD_MISSING, e.getDmlType(0));
            Assert.areEqual('Company', e.getDmlFieldNames(0)[0]);
        }
        Assert.isTrue(hit);
        Contact row = seed()[0];
        row.LastName = null;
        Assert.isFalse(Database.update(row, false).isSuccess());
    }

    @IsTest
    static void singleAssignmentRequiresOneRow() {
        Integer failures = 0;
        try { Contact none = [SELECT Id FROM Contact]; } catch (QueryException e) { failures++; }
        try { load(UserInfo.getUserId()); } catch (QueryException e) { failures++; }
        try { AggregateResult empty = [SELECT Title, COUNT(Id) n FROM Contact GROUP BY Title]; } catch (QueryException e) { failures++; }
        List<Contact> rows = seed();
        Contact target;
        try { target = [SELECT Id FROM Contact]; } catch (QueryException e) { failures++; }
        try { AggregateResult many = [SELECT Title, COUNT(Id) n FROM Contact GROUP BY Title]; } catch (QueryException e) { failures++; }
        try { target = Database.query('SELECT Id FROM Contact'); } catch (QueryException e) { failures++; }
        try { loadDynamic('SELECT Id FROM Contact'); } catch (QueryException e) { failures++; }
        Assert.areEqual(7, failures);
        Assert.areEqual('Alpha', load(rows[0].Id).LastName);
    }

    @IsTest
    static void aggregates() {
        Assert.areEqual(0, totals().get('n'));
        seed();
        Assert.areEqual(2, totals().get('n'));
        AggregateResult ar = [SELECT MIN(LastName) lo, MAX(LastName) hi, COUNT(Id) n FROM Contact];
        Assert.areEqual('Alpha', ar.get('lo'));
        Assert.areEqual('Gamma', ar.get('hi'));
        Assert.areEqual(3, ar.get('n'));
        List<AggregateResult> grouped = [SELECT Title FROM Contact GROUP BY Title];
        Assert.areEqual(2, grouped.size());
        insert new List<Opportunity>{
            new Opportunity(Name = 'A', StageName = 'Prospecting', CloseDate = Date.today(), Amount = 10),
            new Opportunity(Name = 'B', StageName = 'Prospecting', CloseDate = Date.today(), Amount = 30)
        };
        AggregateResult sums = [SELECT SUM(Amount) total, AVG(Amount) mean, MAX(CloseDate) latest FROM Opportunity];
        Assert.areEqual(40, (Decimal) sums.get('total'));
        Assert.areEqual(20, (Decimal) sums.get('mean'));
        Assert.areEqual(Date.today(), (Date) sums.get('latest'));
        AggregateResult dyn = Database.query('SELECT COUNT_DISTINCT(Title) n FROM Contact');
        Assert.areEqual(2, dyn.get('n'));
    }

    @IsTest
    static void dynamicBinds() {
        List<Contact> rows = seed();
        Set<String> names = new Set<String>{'Alpha', 'Beta'};
        String soql = 'SELECT Id FROM Contact WHERE LastName IN :names';
        Assert.areEqual(2, Database.query(soql).size());
        Assert.areEqual(1, Database.query('SELECT Id FROM Contact WHERE LastName = :sharedName').size());
        Assert.areEqual(1, new Finder('Gamma').find('SELECT Id FROM Contact WHERE LastName = :wanted').size());
        Assert.areEqual(2, countFor('Eng', 'SELECT COUNT() FROM Contact WHERE Title = :title'));
        Contact first = rows[0];
        Assert.areEqual(1, Database.query('SELECT Id FROM Contact WHERE Id = :first.Id').size());
        for (Contact row : rows) {
            String each = 'SELECT Id FROM Contact WHERE Id = :row.Id';
            Assert.areEqual(1, Database.query(each).size());
        }
        Database.QueryLocator locator = Database.getQueryLocator(soql);
        Assert.isTrue(locator.iterator().hasNext());
    }

    @IsTest
    static void describeApis() {
        List<Schema.DescribeSObjectResult> described = Schema.describeSObjects(new List<String>{'Contact', 'CoverageRollup__c'});
        Assert.areEqual('Contact', described[0].getName());
        Assert.isTrue(described[1].isCustom());
        Assert.areEqual(1, Schema.describeSObjects(new String[]{'Lead'}, SObjectDescribeOptions.DEFERRED).size());
        Assert.isTrue(Schema.SObjectType.Campaign.fields.getMap().containsKey('name'));
        Assert.isTrue(Schema.SObjectType.CoverageRollup__c.fields.getMap().containsKey('name'));
        Assert.areEqual('LastName', Schema.SObjectType.Contact.fields.LastName.getName());
        Assert.areEqual('003', Schema.SObjectType.Contact.getKeyPrefix());
        Map<String, Schema.SObjectType> globalDescribe = Schema.getGlobalDescribe();
        Assert.isTrue(globalDescribe.containsKey('contact'));
        Assert.isTrue(globalDescribe.containsKey('Contact'));
        Assert.isTrue(globalDescribe.keySet().contains('coveragerollup__c'));
    }
}
