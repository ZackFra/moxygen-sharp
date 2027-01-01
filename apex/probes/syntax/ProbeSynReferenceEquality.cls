@IsTest
private class ProbeSynReferenceEquality {
    @IsTest
    static void check() {
        Account a = new Account(Name = 'A');
        Account b = new Account(Name = 'A');
        Account c = a;
        Assert.isTrue(a === c, 'isTrue(a === c)');
        Assert.isFalse(a === b, 'isFalse(a === b)');
        Assert.isTrue(a !== b, 'isTrue(a !== b)');
    }
}
