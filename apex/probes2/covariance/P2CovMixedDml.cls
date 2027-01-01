@IsTest
private class P2CovMixedDml {
    @IsTest
    static void check() {
        insert new List<SObject>{new Account(Name = 'a'), new Contact(LastName = 'c')};
        Assert.areEqual(1, [SELECT COUNT() FROM Contact], '1 ;; [SELECT COUNT() FROM Contact]');
    }
}
