@IsTest
private class P2CovInstanceOf {
    @IsTest
    static void check() {
        Object o = new List<Account>();
        Assert.isTrue(o instanceof List<SObject>, 'o instanceof List<SObject>');
        Assert.isTrue(o instanceof List<Account>, 'o instanceof List<Account>');
        Assert.isFalse(o instanceof List<Contact>, 'o instanceof List<Contact>');
    }
}
