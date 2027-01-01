@IsTest
private class P2TrgMergeDelete {
    @IsTest
    static void check() {
        Account a = new Account(Name = 'a');
        Account b = new Account(Name = 'b');
        insert new List<Account>{a, b};
        merge a b;
        Assert.areEqual(String.valueOf(a.Id), Trk.text, 'String.valueOf(a.Id) ;; Trk.text');
    }
}
