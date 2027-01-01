@IsTest
private class P2CovArrayCov {
    @IsTest
    static void check() {
        SObject[] s = new Account[]{new Account(Name = 'x')};
        Assert.areEqual('x', ((Account) s[0]).Name, '\'x\' ;; ((Account) s[0]).Name');
    }
}
