@IsTest
private class ProbeSynReferenceEquality {
    @IsTest
    static void check() {
        Account a = new Account(Name = 'A');
        Account b = new Account(Name = 'A');
        Account c = a;
        Assert.isTrue(a === c);
        Assert.isFalse(a === b);
        Assert.isTrue(a !== b);
    }
}
