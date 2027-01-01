@IsTest
private class P2RefSchemaNs {
    @IsTest
    static void check() {
        Assert.isNull(Type.forName('Schema', 'Account'), 'null ;; Type.forName(\'Schema\', \'Account\')');
    }
}
