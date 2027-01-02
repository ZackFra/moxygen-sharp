@IsTest
private class CoverageStrictPutTest {
    static String attempt(SObject record, String field, Object value) {
        try { record.put(field, value); } catch (SObjectException e) { return e.getMessage(); }
        return 'ok';
    }
    @IsTest static void rejectsWrongTypes() {
        Assert.areEqual('Illegal assignment from Integer to Date', attempt(new Opportunity(), 'CloseDate', 1));
        Assert.areEqual('Illegal assignment from String to Decimal', attempt(new Opportunity(), 'Amount', '12'));
        Assert.areEqual('Illegal assignment from Integer to String', attempt(new Account(), 'Name', 1));
        Assert.areEqual('Illegal assignment from String to Boolean', attempt(new Opportunity(), 'IsPrivate', 'true'));
        Assert.areEqual('Illegal assignment from Datetime to Date', attempt(new Opportunity(), 'CloseDate', Datetime.now()));
        Assert.areEqual('ok', attempt(new Opportunity(), 'Amount', 5));
        Assert.areEqual('ok', attempt(new Contact(), 'AccountId', 'abc'));
        SObject a = new Account();
        a.put('Name', UserInfo.getUserId());
        Assert.isTrue(a.get('Name') instanceof String);
    }
    @IsTest static void joinIds() {
        List<Id> ids = new List<Id>{ UserInfo.getUserId() };
        Assert.areEqual(String.valueOf(UserInfo.getUserId()), String.join(ids, ','));
        Assert.areEqual(String.valueOf(UserInfo.getUserId()), String.join(new Set<Id>(ids), ','));
    }
}
