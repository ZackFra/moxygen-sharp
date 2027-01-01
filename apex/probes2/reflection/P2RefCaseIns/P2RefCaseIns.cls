@IsTest
private class P2RefCaseIns {
    @IsTest
    static void check() {
        Assert.isNotNull(Type.forName('p2thing'), 'Type.forName(\'p2thing\')');
    }
}
