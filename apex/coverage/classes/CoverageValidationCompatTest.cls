@IsTest
private class CoverageValidationCompatTest {
    static final String PREFIX = 'ValRep';

    global interface Queryable {
        Queryable toLabel(String field);
        Queryable isIn(Iterable<Object> values);
        Integer size();
    }

    class Q implements Queryable {
        Integer n = 0;
        public Queryable toLabel(String field) { n++; return this; }
        public Queryable isIn(Iterable<Object> values) { n += 10; return this; }
        public Integer size() { return n; }
    }

    class Batch implements Database.Batchable<Map<String, Object>> {
        public Iterable<Map<String, Object>> start( Database.BatchableContext ctx ) { return new List<Map<String, Object>>(); }
        public void execute(Database.BatchableContext ctx, List<Map<String, Object>> rows) {}
        public void finish(Database.BatchableContext ctx) {}
    }

    class Limit1 {}
    class Holder {
        Object raw = new Limit1();
        public Limit1 limit1 { get { return (Limit1) raw; } }
    }

    class Aggs {
        String add(List<AggregateResult> rows) { return 'agg'; }
        String add(List<Map<String, Object>> rows) { return 'map'; }
        List<SObject> rows() { return new List<SObject>(); }
        String pick() { return new Aggs().add(this.rows()); }
    }

    class Boom implements Database.Batchable<SObject> {
        public Database.QueryLocator start(Database.BatchableContext ctx) { return Database.getQueryLocator('SELECT Id FROM User LIMIT 1'); }
        public void execute(Database.BatchableContext ctx, List<SObject> rows) { throw new IllegalArgumentException('boom'); }
        public void finish(Database.BatchableContext ctx) {}
    }
    class Watch implements Database.Batchable<SObject> {
        public Database.QueryLocator start(Database.BatchableContext ctx) { return Database.getQueryLocator('SELECT Id FROM User LIMIT 1'); }
        public void execute(Database.BatchableContext ctx, List<SObject> rows) {}
        public void finish(Database.BatchableContext ctx) { seen = [SELECT CompletedDate FROM AsyncApexJob WHERE Id = :ctx.getJobId()].CompletedDate; }
    }
    static Datetime seen;

    @IsTest
    static void batchFinish() {
        Test.startTest();
        Database.executeBatch(new Watch());
        Test.stopTest();
        Assert.isNotNull(seen);
    }

    @IsTest
    static void batchError() {
        String caught;
        try {
            Test.startTest();
            Database.executeBatch(new Boom());
            Test.stopTest();
        } catch (IllegalArgumentException e) { caught = e.getMessage(); }
        Assert.areEqual('boom', caught);
    }

    class Cb implements Metadata.DeployCallback {
        public void handleResult(Metadata.DeployResult result, Metadata.DeployCallbackContext context) {}
    }

    static Map<String, List<SObject>> grouped(String k) { return new Map<String, List<SObject>>{ k => new List<Account>{ new Account(Name = 'g') } }; }
    static Map<String, List<String>> grouped(String k, String v) { return null; }
    static Map<String, List<SObject>> grouped(String k, SObjectField v) { return grouped(k); }

    static Integer count(Iterable<Id> ids) {
        Queryable q = new Q();
        return q.toLabel('x').isIn(ids).size();
    }

    static String kind(Reports.ColumnDataType t) {
        switch on (t) {
            when INT_DATA { return 'int'; }
            when else { return 'other'; }
        }
    }

    @IsTest
    static void language() {
        Assert.areEqual(11, count(new List<Id>{ UserInfo.getUserId() }));
        Assert.isNotNull(new Holder().limit1);
        Assert.areEqual('agg', new Aggs().pick());
        Assert.areEqual('int', kind(Reports.ColumnDataType.INT_DATA));
        Map<String, List<Account>> g = grouped('a');
        Assert.areEqual('g', g.get('a')[0].Name);
        g = grouped('b', Account.Name);
        Assert.isTrue(g.containsKey('b'));
        Iterable<String> parts = new List<String>{ 'a', 'b' };
        Assert.areEqual('a,b', String.join(parts, ','));
        for (Integer i = 0; i < 1; i++) {
            String v = 'inner';
            Assert.areEqual('inner', v);
        }
        String v = 'outer';
        Assert.areEqual('outer', v);
        Assert.isNotNull(new Batch().start(null));
    }

    @IsTest
    static void schema() {
        ValPlace__c p = new ValPlace__c(Name = 'p', Spot__City__s = 'Oslo');
        insert p;
        Assert.areEqual('Oslo', [SELECT Spot__City__s FROM ValPlace__c WHERE Id = :p.Id].Spot__City__s);
        Assert.areEqual(ValPlace__c.SObjectType, ValPlace__c.getSObjectType());
        Schema.Location loc = new Schema.Location(Name = 'L', LocationType = 'Warehouse');
        Assert.isTrue(loc.isSet(Schema.Location.Name));
        Assert.areEqual('Location', Schema.Location.SObjectType.getDescribe().getName());
        Assert.areEqual(0, [SELECT Id FROM AiJobRun].size());
        ListView lv = [SELECT Name FROM ListView WHERE DeveloperName = 'All' AND SobjectType = 'ValPlace__c'];
        Assert.areEqual('All Places', lv.Name);
    }

    @IsTest
    static void queries() {
        insert new Contact(FirstName = 'Ann', LastName = PREFIX + '1');
        Contact c = [SELECT FirstName FROM Contact WHERE LastName = :CoverageValidationCompatTest.PREFIX + '1'];
        Assert.areEqual('Ann', c.getPopulatedFieldsAsMap().get('FirstName'));
        Contact o = [SELECT Owner.Id FROM Contact WHERE Id = :c.Id];
        Assert.isTrue(o.getPopulatedFieldsAsMap().get('Owner') instanceof SObject);
    }

    @IsTest
    static void reportsAndMetadata() {
        insert new Account(Name = PREFIX + 'A');
        Report r = [SELECT Id FROM Report WHERE DeveloperName = 'Val_Report'];
        Reports.ReportDescribeResult d = Reports.ReportManager.describeReport(r.Id);
        Assert.areEqual(Reports.ColumnDataType.ID_DATA, d.getReportExtendedMetadata().getDetailColumnInfo().get('ACCOUNT_ID').getDataType());
        Reports.ReportFactWithDetails f = (Reports.ReportFactWithDetails) Reports.ReportManager.runReport(r.Id, true).getFactMap().get('T!T');
        Assert.areEqual(1, f.getRows().size());
        List<Metadata.Metadata> found = Metadata.Operations.retrieve(Metadata.MetadataType.Layout, new List<String>{ 'ValPlace__c-Main' });
        Metadata.Layout layout = (Metadata.Layout) found[0];
        Assert.areEqual('Name', layout.layoutSections[0].layoutColumns[0].layoutItems[0].field);
        Assert.areEqual(Metadata.SortOrder.Desc_x, layout.relatedLists[0].sortOrder);
        Metadata.DeployContainer dc = new Metadata.DeployContainer();
        dc.addMetadata(layout);
        Assert.areEqual(1, dc.getMetadata().size());
    }

    @IsTest
    static void runtime() {
        Boolean flag = true;
        if (Limits.getQueries() == 0) flag = false;
        Assert.areEqual('x=false', 'x=' + flag);
        Map<String, Object> m = new Map<String, Object>{ 'id' => '0Af00000000000TEST' };
        Id cast = (Id) m.get('id');
        Assert.isNotNull(cast);
        Dom.Document doc = new Dom.Document();
        doc.load(' <?xml version="1.0"?><a/>');
        Assert.areEqual('a', doc.getRootElement().getName());
        Assert.areEqual('BillingAddress', Account.BillingAddress.getDescribe().getName());
        List<SObject> rows = Database.query('SELECT COUNT(Id) n FROM User');
        List<AggregateResult> aggs = (List<AggregateResult>) rows;
        Assert.areEqual(1, aggs.size());
        RestResponse res = new RestResponse();
        Assert.isNull(res.statusCode);
        Assert.areEqual('ab', EncodingUtil.base64Decode('YWI').toString());
        Id i = '0Af00000000000TEST';
        System.assertEquals('0Af00000000000TEST', i);
        Boolean failed = false;
        try { insert new ContentVersion(Title = 't', PathOnClient = 't.txt', VersionData = EncodingUtil.base64Decode('')); }
        catch (DmlException e) { failed = true; }
        Assert.isTrue(failed);
    }
}
