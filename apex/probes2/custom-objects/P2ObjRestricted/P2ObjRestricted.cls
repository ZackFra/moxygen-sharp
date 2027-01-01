@IsTest
private class P2ObjRestricted {
    @IsTest
    static void check() {
        Assert.isFalse(Database.insert(new Widget__c(Name = 'w', Stage__c = 'Nope'), false).isSuccess(), 'Database.insert(new Widget__c(Name = \'w\', Stage__c = \'Nope\'), false).isSuccess()');
    }
}
