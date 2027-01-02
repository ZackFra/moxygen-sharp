@IsTest
private class CoverageWide9CTest {
    static final Map<String, String> LABEL = new Map<String, String>{ 'a' => 'A' };

    @IsTest static void userMapNamedLabel() {
        Assert.areEqual('A', LABEL.get('a'));
        Assert.areEqual('Hello coverage', Label.get('', 'CoverageGreeting'));
    }

    @IsTest static void triggerRowFieldsIgnoreCase() {
        Lead l = new Lead(LastName = 'wide9c', Company = 'x', Email = 'w9c@example.com');
        insert l;
        Assert.areEqual('w9c@example.com', [SELECT Company FROM Lead WHERE Id = :l.Id].Company);
    }

    @IsTest static void searchException() {
        try {
            throw new SearchException('bad');
        } catch (SearchException e) {
            Assert.areEqual('System.SearchException', e.getTypeName());
        }
    }

    @IsTest static void queryMustStartWithSelect() {
        try {
            Database.query('SSSSSS Id FROM Account');
            Assert.fail('Expected QueryException');
        } catch (QueryException e) {
            Assert.areEqual('unexpected token: \'SSSSSS\'', e.getMessage());
        }
    }

    @IsTest static void soqlNumbersIgnoreScale() {
        CoverageFormula__c r = new CoverageFormula__c(Name = 'w9c', Qty__c = 4, Price__c = 25);
        insert r;
        Set<Decimal> scaled = new Set<Decimal>{ Decimal.valueOf('100.00') };
        Set<Decimal> whole = new Set<Decimal>{ 100 };
        Decimal one = Decimal.valueOf('4.00');
        Assert.areEqual(1, [SELECT COUNT() FROM CoverageFormula__c WHERE Qty__c = :one]);
        Assert.areEqual(0, [SELECT COUNT() FROM CoverageFormula__c WHERE Qty__c != :one]);
        Assert.areEqual(1, [SELECT COUNT() FROM CoverageFormula__c WHERE Total__c IN :scaled]);
        Assert.areEqual(1, [SELECT COUNT() FROM CoverageFormula__c WHERE Total__c IN :whole]);
        Assert.areEqual(0, [SELECT COUNT() FROM CoverageFormula__c WHERE Total__c NOT IN :whole]);
        Decimal total = [SELECT Total__c FROM CoverageFormula__c WHERE Id = :r.Id].Total__c;
        Assert.areEqual('100.00', '' + total);
    }

    @IsTest static void workspaceDocFilesIntoLibrary() {
        ContentWorkspace w = new ContentWorkspace(Name = 'W9C');
        insert w;
        ContentVersion v = new ContentVersion(Title = 'H', PathOnClient = 'H.pdf', VersionData = Blob.valueOf('hello'));
        insert v;
        Id doc = [SELECT ContentDocumentId FROM ContentVersion WHERE Id = :v.Id].ContentDocumentId;
        insert new ContentWorkspaceDoc(ContentWorkspaceId = w.Id, ContentDocumentId = doc);
        ContentDocument d = [SELECT ParentId, PublishStatus FROM ContentDocument WHERE Id = :doc];
        Assert.areEqual(w.Id, d.ParentId);
        Assert.areEqual('P', d.PublishStatus);
    }

    @IsTest static void eventLogsNeedPermission() {
        Assert.isTrue(Schema.SObjectType.EventLogFile.isAccessible());
        User u = new User(LastName = 'W9', Alias = 'w9c', Email = 'w9c@example.com', Username = 'w9c@example.com',
            TimeZoneSidKey = 'GMT', LocaleSidKey = 'en_US', EmailEncodingKey = 'UTF-8', LanguageLocaleKey = 'en_US',
            ProfileId = [SELECT Id FROM Profile WHERE Name = 'Standard User'].Id);
        insert u;
        System.runAs(u) {
            Assert.isFalse(Schema.SObjectType.EventLogFile.isAccessible());
        }
    }
}
