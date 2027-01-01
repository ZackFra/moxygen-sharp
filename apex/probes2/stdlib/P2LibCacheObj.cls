@IsTest
private class P2LibCacheObj {
    @IsTest
    static void check() {
        Cache.Org.put('acct', new Account(Name = 'c'), 600, Cache.Visibility.ALL, false);
        Assert.areEqual('c', ((Account) Cache.Org.get('acct')).Name, '\'c\' ;; ((Account) Cache.Org.get(\'acct\')).Name');
    }
}
