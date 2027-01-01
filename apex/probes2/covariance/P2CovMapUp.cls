@IsTest
private class P2CovMapUp {
    @IsTest
    static void check() {
        Map<Id, Account> m = new Map<Id, Account>();
        insert new Account(Name = 'x');
        m.putAll([SELECT Id, Name FROM Account]);
        Map<Id, SObject> g = m;
        Assert.areEqual('x', g.values()[0].get('Name'), '\'x\' ;; g.values()[0].get(\'Name\')');
    }
}
