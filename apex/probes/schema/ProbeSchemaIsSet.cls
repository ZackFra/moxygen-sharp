@IsTest
private class ProbeSchemaIsSet {
    @IsTest
    static void check() {
        Account a = new Account(Name = 'A');
        Assert.isTrue(a.isSet('Name'));
        Assert.isFalse(a.isSet('Phone'));
    }
}
