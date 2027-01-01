@IsTest
private class P2LibVerParts {
    @IsTest
    static void check() {
        Version v = new Version(1, 2, 3);
        Assert.areEqual(1, v.major(), '1 ;; v.major()');
        Assert.areEqual(2, v.minor(), '2 ;; v.minor()');
        Assert.areEqual(3, v.patch(), '3 ;; v.patch()');
        Assert.isNull(new Version(1, 2).patch(), 'new Version(1, 2).patch()');
    }
}
