@IsTest
private class CoverageWide4ATest {
    class Handler {
        Integer count;
        Handler() { this(Trigger.new, Trigger.oldMap); }
        Handler(List<SObject> rows, Map<Id, SObject> old) { count = rows == null ? 0 : rows.size(); }
    }
    virtual class BaseException extends Exception {}
    class ChildException extends BaseException {
        ChildException(Integer code, String text) { this('x' + code + text); }
    }
    class Batch implements Database.Batchable<SObject> {
        public Database.QueryLocator start(Database.BatchableContext bc) { return Database.getQueryLocator([SELECT Id FROM Contact]); }
        public void execute(Database.BatchableContext bc, List<SObject> scope) {}
        public void finish(Database.BatchableContext bc) {}
    }
    static Boolean pick(Integer n, Map<String, Object> m) {
        if (n == 0)
            return m.get('a') == 'b';
        return false;
    }

    @IsTest
    static void language() {
        List<String> items = null;
        Integer seen = 0;
        for (String s : items == null ? new List<String>{ 'a', 'b' } : items) seen++;
        Assert.areEqual(2, seen);
        Assert.isTrue(pick(0, new Map<String, Object>{ 'a' => 'b' }));
        Assert.areEqual(0, new Handler().count);
        Assert.areEqual('x1y', new ChildException(1, 'y').getMessage());
    }

    @IsTest
    static void queries() {
        Contact c = new Contact(LastName = 'Demo:one');
        insert c;
        Assert.areEqual(1, [SELECT COUNT() FROM Contact WHERE LastName = 'Demo:one' WITH SYSTEM_MODE]);
        Map<String, Object> row = new Map<String, Object>{ 'id' => String.valueOf(c.Id) };
        Contact found = [SELECT HasOptedOutOfEmail FROM Contact WHERE Id = :(Id) row.get('id')];
        Assert.isFalse(found.HasOptedOutOfEmail);
        Set<Date> days = new Set<Date>{ Datetime.now().dateGmt(), Datetime.now().dateGmt().addDays(-3) };
        Assert.areEqual(1, [SELECT Id FROM Contact WHERE Day_Only(CreatedDate) in :days].size());
        Set<Date> other = new Set<Date>{ Datetime.now().dateGmt().addDays(-3) };
        Assert.areEqual(0, [SELECT Id FROM Contact WHERE DAY_ONLY(CreatedDate) IN :other].size());
        Assert.areEqual('System Administrator', [SELECT Name FROM Profile WHERE PermissionsModifyAllData = TRUE AND UserType = 'Standard' ORDER BY CreatedDate LIMIT 1].Name);
        String one = 'Demo:one';
        String two = 'other';
        Assert.areEqual(1, [SELECT COUNT() FROM Contact WHERE LastName IN (:one, :two)]);
        Assert.areEqual(1, [SELECT COUNT() FROM Contact WHERE LastName IN (:two, 'Demo:one')]);
        Id me = UserInfo.getUserId();
        Assert.areEqual(1, [SELECT COUNT() FROM PermissionSetAssignment WHERE AssigneeId = :me AND PermissionSet.PermissionsManageInteraction = TRUE]);
        Assert.areEqual(0, [SELECT COUNT() FROM PermissionSetAssignment WHERE AssigneeId = :me AND PermissionSet.PermissionsApiUserOnly = TRUE]);
        Database.QueryLocatorIterator it = new Batch().start(null).iterator();
        Assert.isTrue(it.hasNext());
    }

    @IsTest
    static void library() {
        Assert.areEqual('Müller €AB&apos;&bogus;', 'M&uuml;ller&nbsp;&euro;&#65;&#x42;&apos;&bogus;'.unescapeHtml4());
        Assert.areEqual('&euro;', '&euro;'.unescapeHtml3());
        try { JSON.deserializeUntyped('068CCC'); Assert.fail('leading zero'); } catch (JSONException e) {}
        Assert.areEqual(12, JSON.deserializeUntyped('12abc'));
        Assert.areEqual('INVALID_ACCESS_LEVEL', StatusCode.INVALID_ACCESS_LEVEL.name());
        Set<String> codes = new Set<String>();
        for (StatusCode code : StatusCode.values()) codes.add(code.name());
        Assert.isTrue(codes.contains('DUPLICATE_VALUE'));
        Messaging.CustomNotification n = new Messaging.CustomNotification();
        n.setNotificationTypeId('x');
        n.setTargetId('y');
        n.setTargetPageRef('{}');
        n.setSenderId('z');
        n.send(new Set<String>());
        Assert.areEqual('Account', Schema.describeTabs()[0].getTabs()[0].getSobjectName());
    }

    @IsTest
    static void derived() {
        Case k = new Case(Subject = 's');
        insert k;
        Assert.areEqual(8, [SELECT CaseNumber FROM Case WHERE Id = :k.Id].CaseNumber.length());
        Assert.isFalse([SELECT IsClosed FROM Case WHERE Id = :k.Id].IsClosed);
        update new Case(Id = k.Id, Status = 'Closed');
        Assert.isTrue([SELECT IsClosed FROM Case WHERE Id = :k.Id].IsClosed);
        ContentVersion v = new ContentVersion(Title = 't', PathOnClient = 't.txt', VersionData = Blob.valueOf('x'));
        insert v;
        v = [SELECT VersionNumber, ContentDocumentId FROM ContentVersion WHERE Id = :v.Id];
        Assert.areEqual('1', v.VersionNumber);
        ContentVersion w = new ContentVersion(Title = 't', PathOnClient = 't.txt', VersionData = Blob.valueOf('y'), ContentDocumentId = v.ContentDocumentId);
        insert w;
        Assert.areEqual('2', [SELECT VersionNumber FROM ContentVersion WHERE Id = :w.Id].VersionNumber);
        Product2 p = new Product2(Name = 'p');
        insert p;
        PricebookEntry e = new PricebookEntry(Pricebook2Id = Test.getStandardPricebookId(), Product2Id = p.Id, UnitPrice = 50, IsActive = true);
        insert e;
        Opportunity o = new Opportunity(Name = 'o', StageName = 'Prospecting', CloseDate = Date.today());
        insert o;
        OpportunityLineItem li = new OpportunityLineItem(OpportunityId = o.Id, PricebookEntryId = e.Id, Quantity = 2, UnitPrice = 40);
        insert li;
        Assert.areEqual('p', [SELECT Product2.Name FROM OpportunityLineItem WHERE Id = :li.Id].Product2.Name);
        Assert.areEqual(50, [SELECT ListPrice FROM OpportunityLineItem WHERE Id = :li.Id].ListPrice);
    }

    @IsTest
    static void credentials() {
        ConnectApi.ExternalCredentialInput ext = new ConnectApi.ExternalCredentialInput();
        ext.developerName = 'Ext';
        ext.masterLabel = 'Ext';
        ext.authenticationProtocol = ConnectApi.CredentialAuthenticationProtocol.Custom;
        ConnectApi.NamedCredentials.createExternalCredential(ext);
        ext.masterLabel = 'Ext2';
        Assert.areEqual('Ext2', ConnectApi.NamedCredentials.updateExternalCredential('Ext', ext).masterLabel);
        ConnectApi.NamedCredentialInput input = new ConnectApi.NamedCredentialInput();
        input.developerName = 'Nc';
        input.masterLabel = 'Nc';
        input.calloutUrl = 'https://example.com';
        ConnectApi.NamedCredentials.createNamedCredential(input);
        input.calloutUrl = 'https://example.org';
        ConnectApi.NamedCredential updated = ConnectApi.NamedCredentials.updateNamedCredential('Nc', input);
        Assert.areEqual('https://example.org', updated.calloutUrl);
        Assert.isTrue(updated.calloutStatus != ConnectApi.CalloutStatus.Disabled);
    }
}
