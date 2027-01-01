@IsTest
private class P2LibIdConv {
    @IsTest
    static void check() {
        String s = String.valueOf(UserInfo.getUserId());
        Assert.areEqual(18, s.length(), '18 ;; s.length()');
        Id i = Id.valueOf(s.left(15));
        Assert.areEqual(s, String.valueOf(i), 's ;; String.valueOf(i)');
        Assert.areEqual('005', s.left(3), '\'005\' ;; s.left(3)');
    }
}
