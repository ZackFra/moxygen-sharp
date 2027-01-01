@IsTest
private class P2RefNs {
    @IsTest
    static void check() {
        Assert.isNotNull(Type.forName('', 'P2Thing'), 'Type.forName(\'\', \'P2Thing\')');
        Assert.isNotNull(Type.forName(null, 'P2Thing'), 'Type.forName(null, \'P2Thing\')');
    }
}
