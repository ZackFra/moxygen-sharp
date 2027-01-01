@IsTest
private class P2LibVerCmp {
    @IsTest
    static void check() {
        Assert.areEqual(0, new Version(1, 2).compareTo(new Version(1, 2)), '0 ;; new Version(1, 2).compareTo(new Version(1, 2))');
        Assert.isTrue(new Version(1, 2).compareTo(new Version(1, 10)) < 0, 'new Version(1, 2).compareTo(new Version(1, 10)) < 0');
        Assert.isTrue(new Version(2, 0).compareTo(new Version(1, 9)) > 0, 'new Version(2, 0).compareTo(new Version(1, 9)) > 0');
        Assert.isTrue(new Version(1, 2, 3).compareTo(new Version(1, 2, 4)) < 0, 'new Version(1, 2, 3).compareTo(new Version(1, 2, 4)) < 0');
    }
}
