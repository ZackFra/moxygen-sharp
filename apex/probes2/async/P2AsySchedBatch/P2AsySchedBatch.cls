@IsTest
private class P2AsySchedBatch {
    @IsTest
    static void check() {
        Id j = System.scheduleBatch(new B(), 'later', 5);
        Assert.areEqual(1, [SELECT COUNT() FROM CronTrigger WHERE Id = :j], '1 ;; [SELECT COUNT() FROM CronTrigger WHERE Id = :j]');
    }
}
