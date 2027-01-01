@IsTest
private class ProbeDmlMerge {
    @IsTest
    static void check() {
        Account master = new Account(Name = 'M');
        Account dup = new Account(Name = 'D');
        insert new List<Account>{master, dup};
        insert new Contact(LastName = 'Kid', AccountId = dup.Id);
        merge master dup;
        Assert.areEqual(1, [SELECT COUNT() FROM Account]);
        Assert.areEqual(master.Id, [SELECT AccountId FROM Contact].AccountId);
    }
}
