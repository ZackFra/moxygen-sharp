@IsTest
private class CoverageRecipesCompatTest {
    enum Mode { ON, OFF }
    class Holder {
        Mode mode;
        Boolean unset() { return mode == null; }
        void turnOn() { mode = Mode.ON; }
    }

    static User makeUser(String profileName) {
        Profile p = [SELECT Id FROM Profile WHERE Name = :profileName LIMIT 1];
        User u = new User(FirstName = 'Rc', LastName = 'Tester', Alias = 'rctest', Email = 'rc@example.com',
            Username = 'rc.tester@example.com', TimeZoneSidKey = 'GMT', LocaleSidKey = 'en_US',
            EmailEncodingKey = 'UTF-8', LanguageLocaleKey = 'en_US', ProfileId = p.Id);
        insert u;
        return u;
    }

    @IsTest
    static void soqlShapes() {
        Organization org = [SELECT FIELDS(STANDARD) FROM Organization LIMIT 1];
        Assert.isNotNull(org.Id);
        Account a = new Account(Name = 'A');
        Account b = new Account(Name = 'B');
        insert new List<Account>{ a, b };
        Set<Id> ids = new Set<Id>{ a.Id, b.Id };
        Assert.areEqual(2, [SELECT Id FROM Account WHERE Id = :ids].size());
        List<Account> ordered = [SELECT Id FROM Account ORDER BY Id ASC];
        Id first = ordered[0].Id;
        Assert.areEqual(1, [SELECT Id FROM Account WHERE Id > :first].size());
    }

    @IsTest
    static void dmlErrors() {
        String msg = '';
        try { update new Account(Name = 'x'); } catch (DmlException e) { msg = e.getMessage(); }
        Assert.isTrue(msg.contains('Id not specified in an update call'), msg);
        msg = '';
        try { upsert new Account(Id = '0019A000008GTAYQA4', Name = 'x'); } catch (DmlException e) { msg = e.getMessage(); }
        Assert.isTrue(msg.contains('invalid cross reference id'), msg);
        Account a = new Account(Name = 'A');
        insert a;
        delete a;
        msg = '';
        try { delete a; } catch (DmlException e) { msg = e.getMessage(); }
        Assert.isTrue(msg.contains('entity is deleted'), msg);
        Account none = null;
        msg = '';
        try { delete none; } catch (NullPointerException e) { msg = e.getMessage(); }
        Assert.areEqual('Attempt to de-reference a null object', msg);
    }

    @IsTest
    static void jsonAndEnum() {
        RestRequest req = new RestRequest();
        String body = req.requestBody.toString();
        String msg = '';
        try { JSON.deserialize(body, List<Account>.class); } catch (NullPointerException e) { msg = e.getMessage(); }
        Assert.areEqual('Argument cannot be null.', msg);
        msg = '';
        try { JSON.deserialize('"}]', List<Account>.class); } catch (JSONException e) { msg = e.getMessage(); }
        Assert.isTrue(msg.startsWith('Malformed JSON:'), msg);
        Holder h = new Holder();
        Assert.isTrue(h.unset());
        h.turnOn();
        Assert.isFalse(h.unset());
    }

    @IsTest
    static void filesAndEmail() {
        Account a = new Account(Name = 'A');
        insert a;
        ContentVersion v = new ContentVersion(Title = 'T', PathOnClient = 't.docx', VersionData = Blob.valueOf('x'), FirstPublishLocationId = a.Id);
        insert v;
        ContentDocumentLink link = [SELECT ContentDocument.FileType, ContentDocument.LatestPublishedVersionId FROM ContentDocumentLink WHERE LinkedEntityId = :a.Id];
        Assert.areEqual('WORD_X', link.ContentDocument.FileType);
        Assert.areEqual(v.Id, link.ContentDocument.LatestPublishedVersionId);
        ContentDistribution d = new ContentDistribution(Name = 'D', ContentVersionId = v.Id);
        insert d;
        Assert.isNotNull([SELECT ContentDownloadUrl FROM ContentDistribution WHERE Id = :d.Id].ContentDownloadUrl);
        EmailMessage m = new EmailMessage(Subject = 's', ToIds = new List<String>{ UserInfo.getUserId() });
        insert m;
        Assert.areEqual('ToAddress', [SELECT RelationType FROM EmailMessageRelation WHERE EmailMessageId = :m.Id].RelationType);
        Assert.areEqual(1, [SELECT Id FROM StaticResource WHERE Name = 'CoverageAccounts'].size());
    }

    @IsTest
    static void setupMetadata() {
        Assert.isNotNull([SELECT ApplicationId FROM AppMenuItem WHERE Name = 'Coverage_App'].ApplicationId);
        PermissionSetGroup g = [SELECT Id, Status FROM PermissionSetGroup WHERE DeveloperName = 'Coverage_Group'];
        User u = makeUser('Minimum Access - Salesforce');
        insert new PermissionSetAssignment(PermissionSetGroupId = g.Id, AssigneeId = u.Id);
        System.runAs(u) {
            Assert.isTrue(CoverageVault__c.SObjectType.getDescribe().isAccessible());
            Assert.isFalse(CoverageEvent__e.SObjectType.getDescribe().isCreateable());
        }
    }

    @IsTest
    static void strippedFields() {
        insert new Account(Name = 'A', TradeStyle = 't');
        List<Account> rows = [SELECT Name, TradeStyle, Phone FROM Account];
        User u = makeUser('Marketing User');
        System.runAs(u) {
            Assert.isFalse(Case.SObjectType.getDescribe().isDeletable());
            Account safe = (Account) Security.stripInaccessible(AccessType.READABLE, rows).getRecords()[0];
            String msg = '';
            try { String s = safe.TradeStyle; } catch (SObjectException e) { msg = e.getMessage(); }
            Assert.isTrue(msg.contains('without querying the requested field'), msg);
        }
    }

    @IsTest
    static void dataWeave() {
        String json = DataWeave.Script.createScript('rcFuncs').execute(new Map<String, Object>{ 'payload' => '[{"a":"box"}]' }).getValueAsString();
        Assert.isTrue(json.contains('"alpha": "boxes"'), json);
        String xml = DataWeave.Script.createScript('rcXml').execute(new Map<String, Object>{ 'payload' => '[1,2]' }).getValueAsString();
        Assert.isTrue(xml.contains('<item n="2">2</item>'), xml);
    }
}
