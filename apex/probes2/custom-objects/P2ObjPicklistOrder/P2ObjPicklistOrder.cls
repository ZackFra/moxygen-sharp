@IsTest
private class P2ObjPicklistOrder {
    @IsTest
    static void check() {
        insert new List<Widget__c>{new Widget__c(Name = 'a', Stage__c = 'Alpha'), new Widget__c(Name = 'z', Stage__c = 'Zeta')};
        Assert.areEqual('z', [SELECT Name FROM Widget__c ORDER BY Stage__c LIMIT 1].Name, '\'z\' ;; [SELECT Name FROM Widget__c ORDER BY Stage__c LIMIT 1].Name');
    }
}
