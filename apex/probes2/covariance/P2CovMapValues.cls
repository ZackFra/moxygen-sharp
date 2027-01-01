@IsTest
private class P2CovMapValues {
    @IsTest
    static void check() {
        List<Account> l = new Map<String, Account>{'k' => new Account(Name = 'v')}.values();
        Assert.areEqual('v', l[0].Name, '\'v\' ;; l[0].Name');
    }
}
