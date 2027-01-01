@IsTest
private class P2LibHashCode {
    @IsTest
    static void check() {
        Assert.areEqual(System.hashCode('abc'), System.hashCode('abc'), 'System.hashCode(\'abc\') ;; System.hashCode(\'abc\')');
    }
}
