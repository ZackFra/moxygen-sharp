@IsTest
private class P2SoqlLikeEscaped {
    @IsTest
    static void check() {
        insert new List<Account>{new Account(Name = 'a_b'), new Account(Name = 'axb')};
        String pattern = 'a\\_b';
        Assert.areEqual(1, [SELECT COUNT() FROM Account WHERE Name LIKE :pattern], '1 ;; [SELECT COUNT() FROM Account WHERE Name LIKE :pattern]');
    }
}
