@IsTest
private class P2TrgAddErrorFieldStr {
    @IsTest
    static void check() {
        Database.SaveResult r = Database.insert(new Account(Name = 'x'), false);
        Assert.areEqual('Industry', r.getErrors()[0].getFields()[0], '\'Industry\' ;; r.getErrors()[0].getFields()[0]');
    }
}
