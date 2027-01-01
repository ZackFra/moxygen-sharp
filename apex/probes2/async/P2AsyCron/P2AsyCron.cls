@IsTest
private class P2AsyCron {
    @IsTest
    static void check() {
        String cron = '0 0 0 15 3 ? 2099';
        Test.startTest();
        Id j = System.schedule('job1', cron, new S());
        CronTrigger ct = [SELECT CronExpression, TimesTriggered, NextFireTime, CronJobDetail.Name FROM CronTrigger WHERE Id = :j];
        Assert.areEqual(cron, ct.CronExpression, 'cron ;; ct.CronExpression');
        Assert.areEqual(0, ct.TimesTriggered, '0 ;; ct.TimesTriggered');
        Assert.areEqual(2099, ct.NextFireTime.year(), '2099 ;; ct.NextFireTime.year()');
        Assert.areEqual('job1', ct.CronJobDetail.Name, '\'job1\' ;; ct.CronJobDetail.Name');
        Test.stopTest();
        Assert.areEqual(String.valueOf(j), Trk.log()[0], 'String.valueOf(j) ;; Trk.log()[0]');
    }
}
