@IsTest
private class P2LimInQueue {
    @IsTest
    static void check() {
        Test.startTest();
        System.enqueueJob(new Q());
        Test.stopTest();
        Assert.areEqual(200, [SELECT NumberOfEmployees FROM Account].NumberOfEmployees, '200 ;; [SELECT NumberOfEmployees FROM Account].NumberOfEmployees');
    }

    class Q implements Queueable { public void execute(QueueableContext c) { insert new Account(Name = 'a', NumberOfEmployees = Limits.getLimitQueries()); } }
}
