@IsTest
private class ProbeSchemaStripInaccessible {
    @IsTest
    static void check() {
        SObjectAccessDecision d = Security.stripInaccessible(AccessType.READABLE, new List<Account>{new Account(Name = 'A')});
        Assert.areEqual(1, d.getRecords().size());
    }
}
