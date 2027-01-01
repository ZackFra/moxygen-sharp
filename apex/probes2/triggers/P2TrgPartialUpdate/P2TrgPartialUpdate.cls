@IsTest
private class P2TrgPartialUpdate {
    @IsTest
    static void check() {
        Account a = new Account(Name = 'keep', NumberOfEmployees = 5);
        insert a;
        update new Account(Id = a.Id, Description = 'd');
        Assert.areEqual('keep:5:d', Trk.text, '\'keep:5:d\' ;; Trk.text');
    }
}
