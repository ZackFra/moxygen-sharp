@IsTest
private class CoverageWide5BTest {
    static final String A = 'alpha Triggered';
    static final String B = 'beta';
    static final AccessLevel DEFAULT_LEVEL = AccessLevel.USER_MODE;
    AccessLevel accessLevel;

    virtual class BaseError extends Exception {}
    class MidError extends BaseError {}
    class LeafError extends MidError {}

    class Wrapped extends Exception {
        Exception inner;
        Wrapped(String m, Exception e) { this(e); inner = e; }
        public override Integer getNumDml() { return inner.getNumDml(); }
        public override Integer getDmlIndex(Integer i) { return inner.getDmlIndex(i); }
        public override String getDmlMessage(Integer i) { return inner.getDmlMessage(i); }
        public override System.StatusCode getDmlType(Integer i) { return inner.getDmlType(i); }
        public override List<String> getDmlFieldNames(Integer i) { return inner.getDmlFieldNames(i); }
        public override List<Schema.SObjectField> getDmlFields(Integer i) { return inner.getDmlFields(i); }
    }

    class Inner {
        public override String toString() { return 'k_' + toString(5); }
    }
    static String toString(Object o) { return String.valueOf(o); }

    class Svc { Integer query(String s) { return 7; } }

    static Object pick(Object o) { return o; }
    static Decimal none() { return null; }
    static Integer count(List<Object> l) { return l.size(); }

    @IsTest static void languageShapes() {
        System.assertEquals('k_5', new Inner().toString());
        String s = 'a';
        System.assertEquals('ab', (+s + 'b'));
        AccessLevel accessLevel = AccessLevel.SYSTEM_MODE;
        System.assertEquals(AccessLevel.SYSTEM_MODE, accessLevel);
        System.assertEquals(AccessLevel.USER_MODE, DEFAULT_LEVEL);
        Svc database = new Svc();
        System.assertEquals(7, database.query('x'));
        System.assertEquals(2, count(Database.insert(new List<Account>{ new Account(Name = 'a'), new Account(Name = 'b') })));
        System.assertNotEquals(null, new System.QueueableDuplicateSignature.Builder().addString('abc').build());
        Id i = (Id) pick('001000000000001AAA');
        System.assertEquals('001000000000001AAA', String.valueOf(i));
        Account acc;
        Decimal d = acc?.AnnualRevenue ?? none();
        System.assertEquals(null, d);
    }

    @IsTest static void exceptions() {
        try { throw new LeafError('boom'); } catch (BaseError e) { System.assertEquals('boom', e.getMessage()); }
        try {
            insert new Contact();
            System.assert(false);
        } catch (DmlException e) {
            Exception w = new Wrapped('w', e);
            System.assertEquals(1, w.getNumDml());
            System.assertEquals(0, w.getDmlIndex(0));
            System.assertEquals(StatusCode.REQUIRED_FIELD_MISSING, w.getDmlType(0));
            System.assertEquals('LastName', w.getDmlFieldNames(0)[0]);
            System.assertEquals(e.getDmlMessage(0), w.getDmlMessage(0));
            System.assertEquals(Contact.LastName, w.getDmlFields(0)[0]);
        }
        try { new LeafError('x').getNumDml(); System.assert(false); } catch (TypeException e) { }
    }

    @IsTest static void queries() {
        insert new Account(Name = 'alpha Triggered');
        System.assertEquals(1, [SELECT Id FROM Account WHERE Name IN (:A, :B)].size());
        List<SObject> rows = Database.queryWithBinds('SELECT COUNT(Id) c FROM Account', new Map<String, Object>(), AccessLevel.USER_MODE);
        AggregateResult r = (AggregateResult) rows[0];
        System.assertEquals(1, r.get('c'));
        Account j = (Account) JSON.deserialize('{"CreatedById":"' + UserInfo.getUserId() + '"}', Account.class);
        System.assertEquals(null, j.CreatedBy);
    }

    @IsTest static void customObjects() {
        Wide5B__c rec = new Wide5B__c(Name = 'n1');
        insert rec;
        rec = [SELECT Name, Note__c, (SELECT Id FROM ContentDocumentLinks) FROM Wide5B__c];
        System.assertEquals('n1_x', rec.Note__c);
        System.assertEquals(0, rec.ContentDocumentLinks.size());
        rec.Name = 'n2';
        update rec;
        System.assertEquals('n2_x', [SELECT Note__c FROM Wide5B__c].Note__c);
        insert new Wide5B__History(ParentId = rec.Id, Field = 'Note__c');
        System.assertEquals(1, [SELECT Id FROM Wide5B__History WHERE ParentId = :rec.Id].size());
        CoverageMetaLink__mdt link = [SELECT NamespacePrefix, Parent__r.DeveloperName FROM CoverageMetaLink__mdt LIMIT 1];
        System.assertEquals(null, link.NamespacePrefix);
        System.assertEquals('Default', link.Parent__r?.DeveloperName);
    }

    @IsTest static void platformApis() {
        Reports.ReportMetadata md = new Reports.ReportMetadata();
        Reports.ReportType t = new Reports.ReportType();
        t.setType('AccountList');
        md.setReportType(t);
        Reports.StandardDateFilter f = new Reports.StandardDateFilter();
        f.setColumn('CREATED_DATE');
        md.setStandardDateFilter(f);
        System.assertEquals('AccountList', md.getReportType().getType());
        System.assertEquals('CREATED_DATE', md.getStandardDateFilter().getColumn());
        try {
            Formula.builder().withType(Account.SObjectType).withReturnType(FormulaEval.FormulaReturnType.BOOLEAN).withFormula('TODAY()').build();
            System.assert(false);
        } catch (FormulaValidationException e) {
            System.assertEquals('Formula result is data type (Date), incompatible with expected data type (Boolean).', e.getMessage());
        }
        Map<String, FormulaEval.FormulaReturnType> kinds = new Map<String, FormulaEval.FormulaReturnType>{ 'A' => FormulaEval.FormulaReturnType.DATE };
        FormulaEval.FormulaReturnType missing = kinds.get('B');
        System.assertEquals(null, missing);
        Dom.Document doc = new Dom.Document();
        doc.load('<a><b/></a><');
        System.assertEquals('a', doc.getRootElement().getName());
    }

    @IsTest static void partialUpdateOfUnknownId() {
        List<Database.SaveResult> r = Database.update(new List<Account>{ new Account(Id = '001000000000001') }, false);
        System.assertEquals(false, r[0].isSuccess());
        System.assertEquals(StatusCode.INVALID_CROSS_REFERENCE_KEY, r[0].getErrors()[0].getStatusCode());
        System.assertEquals('UNDELETE_FAILED', String.valueOf(Database.undelete(new List<Id>{ '001000000000001' }, false)[0].getErrors()[0].getStatusCode()));
    }

    @IsTest static void setupRows() {
        PermissionSet p = new PermissionSet(Name = 'W5b', Label = 'W5b');
        insert p;
        insert new PermissionSetAssignment(AssigneeId = UserInfo.getUserId(), PermissionSetId = p.Id);
        System.assertEquals(1, [SELECT Id FROM PermissionSetAssignment WHERE PermissionSetId = :p.Id AND PermissionSet.IsOwnedByProfile = false].size());
        System.assertEquals(1, [SELECT Id FROM CustomNotificationType WHERE DeveloperName = 'Wide5B_Alert'].size());
    }
}
