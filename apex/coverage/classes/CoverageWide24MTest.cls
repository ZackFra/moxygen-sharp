@IsTest
private class CoverageWide24MTest {
    static Set<Id> missing;

    @IsTest
    static void nullSetBindMatchesNull() {
        Account a = new Account(Name = 'W24M');
        insert a;
        insert new List<Contact>{ new Contact(LastName = 'W24Ma', AccountId = a.Id), new Contact(LastName = 'W24Mb') };
        Set<Id> ids = null;
        Assert.areEqual(1, [SELECT COUNT() FROM Contact WHERE LastName LIKE 'W24M%' AND AccountId IN :ids]);
        Assert.areEqual(1, [SELECT COUNT() FROM Contact WHERE LastName LIKE 'W24M%' AND AccountId NOT IN :missing]);
        List<Contact> rows = [SELECT LastName FROM Contact WHERE LastName LIKE 'W24M%' AND AccountId IN :ids];
        Assert.areEqual('W24Mb', rows[0].LastName);
        Assert.areEqual(0, [SELECT COUNT() FROM Contact WHERE LastName LIKE 'W24M%' AND CALENDAR_YEAR(Birthdate) IN :new Set<Integer>()]);
        List<Id> none = null;
        try {
            Integer n = [SELECT COUNT() FROM Contact WHERE AccountId IN :none];
            Assert.fail('A null list should fail');
        } catch (NullPointerException e) {
            Assert.isNotNull(e);
        }
    }

    @IsTest
    static void objectListBindIsRejected() {
        Map<String, Object> binds = new Map<String, Object>{ 'o' => new List<Object>{ 'x' }, 's' => new List<String>{ 'W24M' } };
        try {
            Database.countQueryWithBinds('SELECT COUNT() FROM Account WHERE Name IN :o', binds, AccessLevel.SYSTEM_MODE);
            Assert.fail('List<Object> should be rejected');
        } catch (QueryException e) {
            Assert.areEqual('Invalid bind expression type of ANY for column of type String', e.getMessage());
        }
        Assert.areEqual(0, Database.countQueryWithBinds('SELECT COUNT() FROM Account WHERE Name IN :s', binds, AccessLevel.SYSTEM_MODE));
        List<Object> upcast = new List<String>{ 'W24M' };
        binds.put('u', upcast);
        Assert.areEqual(0, Database.countQueryWithBinds('SELECT COUNT() FROM Account WHERE Name IN :u', binds, AccessLevel.SYSTEM_MODE));
    }
}
