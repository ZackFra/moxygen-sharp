@IsTest
private class ProbeSchemaStripInaccessible {
    @IsTest
    static void check() {
        List<Account> rows = new List<Account>{new Account(Name = 'A')};
        SObjectAccessDecision d = Security.stripInaccessible(AccessType.READABLE, rows);
        Assert.areEqual(1, d.getRecords().size(), 'areEqual(1, d.getRecords().size())');
    }
}
