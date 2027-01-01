@IsTest
private class P2TrgRecursionGuard {
    @IsTest
    static void check() {
        insert new Account(Name = 'r');
        Assert.areEqual(2, Trk.calls, '2 ;; Trk.calls');
    }
}
