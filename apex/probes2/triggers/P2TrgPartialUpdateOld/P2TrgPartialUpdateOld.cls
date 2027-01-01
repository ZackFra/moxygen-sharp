@IsTest
private class P2TrgPartialUpdateOld {
    @IsTest
    static void check() {
        Account a = new Account(Name = 'keep', Industry = 'Energy');
        insert a;
        update new Account(Id = a.Id, Industry = 'Banking');
        Assert.areEqual('Energy', Trk.text, '\'Energy\' ;; Trk.text');
    }
}
