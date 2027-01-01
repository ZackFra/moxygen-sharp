@IsTest
private class P2ObjValidation {
    @IsTest
    static void check() {
        Database.SaveResult r = Database.insert(new Tick__c(Req__c = 'r', Qty__c = -1), false);
        Assert.isFalse(r.isSuccess(), 'r.isSuccess()');
        Assert.areEqual('Negative qty', r.getErrors()[0].getMessage(), '\'Negative qty\' ;; r.getErrors()[0].getMessage()');
        Assert.areEqual('Qty__c', r.getErrors()[0].getFields()[0], '\'Qty__c\' ;; r.getErrors()[0].getFields()[0]');
    }
}
