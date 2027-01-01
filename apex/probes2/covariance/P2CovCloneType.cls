@IsTest
private class P2CovCloneType {
    @IsTest
    static void check() {
        List<SObject> s = new List<Account>{new Account(Name = 'x')};
        List<SObject> c = s.deepClone();
        Assert.isTrue(c[0] instanceof Account, 'c[0] instanceof Account');
        Assert.areEqual(Account.SObjectType, c.getSObjectType(), 'Account.SObjectType ;; c.getSObjectType()');
    }
}
