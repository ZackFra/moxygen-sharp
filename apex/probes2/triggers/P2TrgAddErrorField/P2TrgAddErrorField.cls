@IsTest
private class P2TrgAddErrorField {
    @IsTest
    static void check() {
        Database.SaveResult r = Database.insert(new Account(Name = 'x'), false);
        Assert.isFalse(r.isSuccess(), 'r.isSuccess()');
        Assert.areEqual('Name', r.getErrors()[0].getFields()[0], '\'Name\' ;; r.getErrors()[0].getFields()[0]');
    }
}
