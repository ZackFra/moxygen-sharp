@IsTest
private class CoverageAccessRulesTest {
    @IsTest
    static void jsonAccessNeverRejectsBothDirections() {
        String message;
        try { JSON.serialize(new CoverageSealedJson()); } catch (JSONException e) { message = e.getMessage(); }
        Assert.areEqual('Type cannot be serialized', message);
        message = null;
        try { JSON.deserialize('{}', CoverageSealedJson.class); } catch (JSONException e) { message = e.getMessage(); }
        Assert.areEqual('Type cannot be deserialized', message);
    }

    @IsTest
    static void namespaceAccessibleMembersWork() {
        Assert.areEqual('hi', CoverageNsVisible.hello());
        CoverageNsVisible v = (CoverageNsVisible) JSON.deserialize('{"SOMEVALUE":"a"}', CoverageNsVisible.class);
        Assert.areEqual('a', v.someValue);
    }

    @IsTest
    static void queriedRowInsertsAsNewRecord() {
        insert new Account(Name = 'n');
        List<SObject> rows = [SELECT Id, Name FROM Account];
        rows[0].put('Id', null);
        insert rows;
        Assert.isNotNull(rows[0].Id);
        Assert.areEqual(2, [SELECT COUNT() FROM Account]);
    }

    @IsTest
    static void unqueriedFieldsThrow() {
        Account a = new Account(Name = 'n', Site = 's');
        insert a;
        Contact c = new Contact(LastName = 'l', AccountId = a.Id);
        insert c;
        Account q = [SELECT Name FROM Account WHERE Id = :a.Id];
        Assert.areEqual(a.Id, q.Id);
        String message;
        try { String s = q.Site; } catch (SObjectException e) { message = e.getMessage(); }
        Assert.areEqual('SObject row was retrieved via SOQL without querying the requested field: Account.Site', message);
        message = null;
        try { q.get('Description'); } catch (SObjectException e) { message = e.getMessage(); }
        Assert.isNotNull(message);
        message = null;
        try { String s = q.clone().Site; } catch (SObjectException e) { message = e.getMessage(); }
        Assert.isNotNull(message);
        message = null;
        SObject d = Database.query('SELECT Name FROM Account WHERE Id = \'' + a.Id + '\'')[0];
        try { d.get('Site'); } catch (SObjectException e) { message = e.getMessage(); }
        Assert.isNotNull(message);
        q.Site = 'z';
        Assert.areEqual('z', q.Site);
        update q;
        Contact k = [SELECT Account.Name FROM Contact WHERE Id = :c.Id];
        Assert.areEqual(a.Id, k.AccountId);
        Assert.areEqual('s', a.Site);
    }
}
