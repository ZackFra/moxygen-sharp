@IsTest
private class P2CfgListDup {
    @IsTest
    static void check() {
        List<Database.SaveResult> r = Database.insert(new List<Lst__c>{new Lst__c(Name = 'k', Val__c = 'v1'), new Lst__c(Name = 'k', Val__c = 'v2')}, false);
        Assert.isTrue(r[0].isSuccess(), 'r[0].isSuccess()');
        Assert.isFalse(r[1].isSuccess(), 'r[1].isSuccess()');
    }
}
