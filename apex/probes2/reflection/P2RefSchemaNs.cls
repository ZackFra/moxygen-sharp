@IsTest
private class P2RefSchemaNs {
    @IsTest
    static void check() {
        Assert.areEqual(Account.class, Type.forName('Schema', 'Account'), 'Account.class ;; Type.forName(\'Schema\', \'Account\')');
    }
}
