@IsTest
private class P2TstTestVisible {
    @IsTest
    static void check() {
        Assert.areEqual(7, Hid.secret(), '7 ;; Hid.secret()');
    }
}
