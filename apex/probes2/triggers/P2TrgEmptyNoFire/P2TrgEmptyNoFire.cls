@IsTest
private class P2TrgEmptyNoFire {
    @IsTest
    static void check() {
        insert new List<Account>();
        Assert.areEqual(0, Trk.calls, '0 ;; Trk.calls');
    }
}
