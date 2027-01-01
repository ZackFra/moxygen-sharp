@IsTest
private class P2TstLoadData {
    @IsTest
    static void check() {
        List<SObject> l = Test.loadData(Account.SObjectType, 'P2Data');
        Assert.areEqual(2, l.size(), '2 ;; l.size()');
        Assert.areEqual(11, [SELECT NumberOfEmployees FROM Account WHERE Name = 'CsvA'].NumberOfEmployees, '11 ;; [SELECT NumberOfEmployees FROM Account WHERE Name = \'CsvA\'].NumberOfEmployees');
    }
}
