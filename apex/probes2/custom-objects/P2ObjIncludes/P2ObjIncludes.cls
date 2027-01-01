@IsTest
private class P2ObjIncludes {
    @IsTest
    static void check() {
        insert new List<Widget__c>{new Widget__c(Name = 'a', Tags__c = 'Red;Blue'), new Widget__c(Name = 'b', Tags__c = 'Green')};
        Assert.areEqual(1, [SELECT COUNT() FROM Widget__c WHERE Tags__c INCLUDES ('Blue')], '1 ;; [SELECT COUNT() FROM Widget__c WHERE Tags__c INCLUDES (\'Blue\')]');
        Assert.areEqual(2, [SELECT COUNT() FROM Widget__c WHERE Tags__c INCLUDES ('Blue', 'Green')], '2 ;; [SELECT COUNT() FROM Widget__c WHERE Tags__c INCLUDES (\'Blue\', \'Green\')]');
        Assert.areEqual(1, [SELECT COUNT() FROM Widget__c WHERE Tags__c INCLUDES ('Red;Blue')], '1 ;; [SELECT COUNT() FROM Widget__c WHERE Tags__c INCLUDES (\'Red;Blue\')]');
        Assert.areEqual(1, [SELECT COUNT() FROM Widget__c WHERE Tags__c EXCLUDES ('Blue')], '1 ;; [SELECT COUNT() FROM Widget__c WHERE Tags__c EXCLUDES (\'Blue\')]');
    }
}
