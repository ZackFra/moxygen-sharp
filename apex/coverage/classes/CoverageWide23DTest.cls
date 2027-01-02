@IsTest
private class CoverageWide23DTest {
    class Mock implements HttpCalloutMock {
        public HttpResponse respond(HttpRequest request) {
            HttpResponse response = new HttpResponse();
            response.setBody('ok');
            return response;
        }
    }

    class Job implements Queueable { public void execute(QueueableContext context) { } }

    class Exceed implements Callable {
        public Object call(String action, Map<String, Object> args) {
            try {
                for (Integer i = 0; i < 101; i++) [SELECT Id FROM Account LIMIT 1];
            } catch (Exception e) {
                Assert.fail('LimitException is not catchable');
            }
            return null;
        }
    }

    static String callout() {
        HttpRequest request = new HttpRequest();
        request.setEndpoint('https://example.com');
        request.setMethod('GET');
        try { return new Http().send(request).getBody(); } catch (CalloutException e) { return e.getMessage(); }
    }

    static String load(SObjectType type, String name) {
        try { Test.loadData(type, name); } catch (Exception e) { return e.getMessage(); }
        return null;
    }

    @IsTest
    static void limitFailureEscapesCatch() {
        Assert.isTrue(Limits.moxygenLimitFailure(new Exceed()).contains('SOQL queries'));
    }

    @IsTest
    static void calloutsAroundSavepoints() {
        Test.setMock(HttpCalloutMock.class, new Mock());
        Savepoint sp = Database.setSavepoint();
        Assert.areEqual('All active Savepoints must be released before making callouts.', callout());
        insert new Wide23DH__c();
        Database.rollback(sp);
        Database.releaseSavepoint(sp);
        Assert.areEqual('ok', callout());
        System.enqueueJob(new Job());
        Assert.isTrue(callout().contains('uncommitted work pending'));
    }

    @IsTest
    static void httpRules() {
        Assert.areEqual('System.Http[]', String.valueOf(new Http()));
        HttpRequest request = new HttpRequest();
        String message;
        try { request.setHeader('a b', 'v'); } catch (CalloutException e) { message = e.getMessage(); }
        Assert.areEqual('Attempt to use invalid header in request', message);
        
        try { request.setTimeout(null); } catch (NullPointerException e) { message = e.getMessage(); }
        Assert.areEqual('Argument 1 cannot be null', message);
        Dom.Document doc = new Dom.Document();
        doc.createRootElement('a', null, null);
        request.setBodyDocument(doc);
        Assert.isNotNull(request.getBodyDocument());
        try { request.setBody('x'); } catch (CalloutException e) { message = e.getMessage(); }
        Assert.areEqual('HTTP XML body already defined', message);
        try { new HttpResponse().getBodyDocument(); } catch (XmlException e) { message = e.getMessage(); }
        Assert.areEqual('No body found in HTTP response', message);
        StaticResourceCalloutMock resource = new StaticResourceCalloutMock();
        resource.setStaticResource('Wide23DJson');
        HttpCalloutMock mock = resource;
        Test.setMock(HttpCalloutMock.class, mock);
        Assert.areEqual('{}', callout());
    }

    @IsTest
    static void cacheRules() {
        Cache.OrgPartition part = Cache.Org.getPartition('Wide23D');
        Assert.areEqual('local.Wide23D', part.getName());
        String message;
        try { part.get('a-b'); } catch (Cache.InvalidParamException e) { message = e.getMessage(); }
        Assert.areEqual('Invalid Key, Key cannot be null or empty and must be alphanumeric', message);
        try { Cache.Session.getPartition('local.Nope'); } catch (Exception e) { message = e.getMessage(); }
        Assert.areEqual('Invalid partition: partition \'local.Nope\' does not exist.', message);
        part.put('k', '1', 300, Cache.Visibility.NAMESPACE, true);
        part.put('k', '2');
        Assert.areEqual('2', part.get('k'));
        Cache.SessionPartition off = Cache.Session.getPartition('local.Wide23D');
        off.put('k', 'v');
        Assert.isNull(off.get('k'));
    }

    @IsTest
    static void settings() {
        Wide23DH__c empty = Wide23DH__c.getOrgDefaults();
        Assert.isNull(empty.SetupOwnerId);
        Assert.areEqual(null, empty.get('Chk__c'));
        Assert.isTrue(empty.isSet('Txt__c'));
        empty.Num__c = 2;
        insert empty;
        Wide23DH__c saved = Wide23DH__c.getOrgDefaults();
        Assert.areEqual('2.00', String.valueOf(saved.Num__c));
        Assert.areEqual(false, saved.Chk__c);
        Assert.isTrue(saved.getPopulatedFieldsAsMap().containsKey('Txt__c'));
        Assert.areEqual(String.valueOf(saved.Id).left(15), saved.Name);
        saved.SetupOwnerId = UserInfo.getUserId();
        update saved;
        Assert.areEqual('W23 (User)', Wide23DH__c.getInstance().Name);
        insert new Wide23DH__c(SetupOwnerId = UserInfo.getOrganizationId());
        saved.SetupOwnerId = UserInfo.getOrganizationId();
        Assert.areEqual(StatusCode.DUPLICATE_VALUE, Database.update(saved, false).getErrors()[0].getStatusCode());

        insert new Wide23DL__c(Name = 'Foo');
        Assert.isNull(Wide23DL__c.getValues(' Foo'));
        Database.SaveResult bad = Database.insert(new Wide23DL__c(Name = 'k', SetupOwnerId = UserInfo.getUserId()), false);
        Assert.areEqual('field integrity exception: SetupOwnerId (id value of incorrect type)', bad.getErrors()[0].getMessage());
    }

    @IsTest
    static void metadata() {
        Assert.isNull(Wide23DM__mdt.getInstance('alpha'));
        Wide23DM__mdt row = Wide23DM__mdt.getInstance('Alpha');
        Assert.areEqual('en_US', row.Language);
        Assert.isTrue(row.isSet('Txt__c'));
        Assert.isTrue(row.getPopulatedFieldsAsMap().containsKey('NamespacePrefix'));
        Assert.areEqual('Par', row.Rel__r.DeveloperName);
        Assert.isNull(row.Rel__r.Txt__c);
        Wide23DM__mdt copy = row.clone();
        copy.Txt__c = 'free';
        Assert.areEqual('free', copy.Txt__c);
    }

    @IsTest
    static void labels() {
        Assert.areEqual('Bonjour', System.Label.wide23dfr);
        Assert.isTrue(System.Label.translationExists('', 'Wide23DFr', 'FR'));
        Assert.isFalse(System.Label.translationExists('', 'Wide23DFr', 'en_US'));
        String message;
        try { System.Label.get('c', 'Wide23DFr'); } catch (InvalidParameterValueException e) { message = e.getMessage(); }
        Assert.areEqual('Invalid or non-existent label: Wide23DFr', message);
        String none;
        try { System.Label.get('', 'Wide23DFr', none); } catch (NullPointerException e) { message = e.getMessage(); }
        Assert.areEqual('Argument 3 cannot be null', message);
    }

    @IsTest
    static void loadData() {
        SObjectType list = Wide23DL__c.SObjectType;
        Assert.areEqual('l1\nl2', ((Wide23DL__c) Test.loadData(list, 'Wide23DMulti')[0]).Txt__c);
        Assert.areEqual('Malformed CSV: \'Wide23DWide\' line 2 has 3 columns, expected 2', load(list, 'Wide23DWide'));
        Assert.areEqual('CSV Parse error (line 2): EOF reached before closing an opened quote', load(list, 'Wide23DOpen'));
        Assert.areEqual('CSV Parse error (line 2): Found unescaped quote. A value with quote should be within a quote', load(list, 'Wide23DQuote'));
        Assert.areEqual('Unknown field: Account.Name', load(Contact.SObjectType, 'Wide23DDot'));
        Assert.areEqual('Content type not allowed for Test.loadData(): application/json', load(list, 'Wide23DJson'));
        Wide23DH__c row = (Wide23DH__c) Test.loadData(Wide23DH__c.SObjectType, 'Wide23DCr')[0];
        Assert.areEqual('1234567.00', String.valueOf(row.Num__c));
        Assert.areEqual(UserInfo.getOrganizationId(), row.SetupOwnerId);
    }
}
