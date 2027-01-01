@IsTest
private class P2SoqlLikeEscaped {
    @IsTest
    static void check() {
        insert new List<Account>{new Account(Name = 'a_b'), new Account(Name = 'axb')};
        Assert.areEqual(1, [SELECT COUNT() FROM Account WHERE Name LIKE 'a\\_b'], '1 ;; [SELECT COUNT() FROM Account WHERE Name LIKE \'a\\\\_b\']');
    }
}
