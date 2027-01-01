@IsTest
private class ProbeDmlClone {
    @IsTest
    static void check() {
        Account a = new Account(Name = 'A');
        insert a;
        Account c = a.clone();
        Assert.isNull(c.Id);
        Assert.areEqual('A', c.Name);
        Assert.areEqual(a.Id, a.clone(true).Id);
    }
}
