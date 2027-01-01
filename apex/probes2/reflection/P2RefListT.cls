@IsTest
private class P2RefListT {
    @IsTest
    static void check() {
        Type t = Type.forName('List<Account>');
        List<Account> l = (List<Account>) t.newInstance();
        Assert.areEqual(0, l.size(), '0 ;; l.size()');
    }
}
