@IsTest
private class P2TrgRecursion {
    @IsTest
    static void check() {
        insert new Account(Name = 'r', NumberOfEmployees = 0);
        Assert.areEqual(3, Trk.calls, '3 ;; Trk.calls');
        Assert.areEqual(3, [SELECT NumberOfEmployees FROM Account].NumberOfEmployees, '3 ;; [SELECT NumberOfEmployees FROM Account].NumberOfEmployees');
    }
}
