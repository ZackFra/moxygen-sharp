@IsTest
private class ProbeSynInstanceOf {
    @IsTest
    static void check() {
        Object o = new Account();
        Assert.isTrue(o instanceof Account, 'isTrue(o instanceof Account)');
        Assert.isFalse(o instanceof Contact, 'isFalse(o instanceof Contact)');
    }
}
