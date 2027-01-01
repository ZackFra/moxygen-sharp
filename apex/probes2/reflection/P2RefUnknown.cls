@IsTest
private class P2RefUnknown {
    @IsTest
    static void check() {
        Assert.isNull(Type.forName('NoSuchClassXyz'), 'Type.forName(\'NoSuchClassXyz\')');
    }
}
