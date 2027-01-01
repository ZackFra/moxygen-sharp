@IsTest
private class P2RefSObjectT {
    @IsTest
    static void check() {
        Type t = Type.forName('Account');
        Assert.isTrue(t.newInstance() instanceof Account, 't.newInstance() instanceof Account');
        Assert.areEqual(Account.class, t, 'Account.class ;; t');
    }
}
