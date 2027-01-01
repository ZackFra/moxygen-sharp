@IsTest
private class P2TrgBulkUndelete {
    @IsTest
    static void check() {
        List<Account> rows = new List<Account>();
        for (Integer i = 0; i < 450; i++) rows.add(new Account(Name = 'B' + i, NumberOfEmployees = 1));
        insert rows;
        delete rows;
        undelete rows;
        Assert.areEqual('200,200,50', String.join(Trk.sizes, ','), '\'200,200,50\' ;; String.join(Trk.sizes, \',\')');
    }
}
