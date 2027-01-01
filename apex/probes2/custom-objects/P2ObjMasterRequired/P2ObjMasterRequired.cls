@IsTest
private class P2ObjMasterRequired {
    @IsTest
    static void check() {
        Assert.isFalse(Database.insert(new WidgetLine__c(Name = '1'), false).isSuccess(), 'Database.insert(new WidgetLine__c(Name = \'1\'), false).isSuccess()');
    }
}
