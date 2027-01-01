@IsTest
private class CoverageSetupObjectsTest {
    @IsTest
    static void apexClassRowsMatchLocalClasses() {
        List<ApexClass> classes = [
            SELECT Id, Name, NamespacePrefix, Status, IsValid, ApiVersion
            FROM ApexClass
            WHERE Name = 'CoverageSetupObjectsTest'
        ];
        Assert.areEqual(1, classes.size(), 'local test class is queryable');
        Assert.areEqual('CoverageSetupObjectsTest', classes[0].Name, 'apex class name');
        Assert.areEqual(null, classes[0].NamespacePrefix, 'unpackaged namespace');
        Assert.areEqual('Active', classes[0].Status, 'apex class status');
        Assert.areEqual(true, classes[0].IsValid, 'apex class valid');
        Assert.areEqual('ApexClass', ApexClass.SObjectType.getDescribe().getName(), 'apex class describe');
        Assert.areEqual('NamespacePrefix', ApexClass.NamespacePrefix.getDescribe().getName(), 'namespace token');
    }

    @IsTest
    static void userLicenseAndBusinessHoursAreSeeded() {
        List<UserLicense> licenses = [SELECT Id, Name, Status, LicenseDefinitionKey FROM UserLicense WHERE Name = 'Salesforce'];
        Assert.areEqual(1, licenses.size(), 'salesforce license');
        Assert.areEqual('Salesforce', licenses[0].Name, 'license name');
        Assert.areEqual('Active', licenses[0].Status, 'license status');
        Assert.areEqual('Name', UserLicense.Name.getDescribe().getName(), 'license name token');

        List<BusinessHours> hours = [SELECT Id, Name, IsDefault, IsActive FROM BusinessHours WHERE IsDefault = true];
        Assert.areEqual(1, hours.size(), 'default hours');
        Assert.areEqual('Default', hours[0].Name, 'hours name');
        Assert.areEqual(true, hours[0].IsDefault, 'default flag');
        Assert.areEqual(BusinessHours.defaultHours(), hours[0].Id, 'default hours id');
        Assert.areEqual('IsDefault', BusinessHours.IsDefault.getDescribe().getName(), 'default token');
        Assert.isTrue(BusinessHours.isWithin(hours[0].Id, Datetime.now()), 'hours helper');
    }

    @IsTest
    static void asyncJobsReflectCurrentTestWork() {
        Test.startTest();
        Id queueableId = System.enqueueJob(new CoverageQueueable());
        List<AsyncApexJob> queued = [
            SELECT Id, Status, JobType, ApexClassId, MethodName
            FROM AsyncApexJob
            WHERE Id = :queueableId
        ];
        Assert.areEqual(1, queued.size(), 'queued job row');
        Assert.areEqual('Queued', queued[0].Status, 'queued status');
        Assert.areEqual('Queueable', queued[0].JobType, 'queueable type');
        Assert.isNotNull(queued[0].ApexClassId, 'queueable class id');
        Assert.areEqual('execute', queued[0].MethodName, 'queueable method');

        Id batchId = Database.executeBatch(new CoverageBatch());
        AsyncApexJob batchJob = [SELECT Status, JobType, ApexClassId FROM AsyncApexJob WHERE Id = :batchId];
        Assert.areEqual('BatchApex', batchJob.JobType, 'batch type');
        Assert.areEqual('Queued', batchJob.Status, 'batch queued');

        CoverageFuture.renameAccount('SetupLater');
        List<AsyncApexJob> futures = [SELECT Status, JobType, MethodName FROM AsyncApexJob WHERE JobType = 'Future'];
        Assert.areEqual(1, futures.size(), 'future job row');
        Assert.areEqual('Queued', futures[0].Status, 'future queued');
        Assert.areEqual('renameAccount', futures[0].MethodName, 'future method');
        Test.stopTest();

        AsyncApexJob finished = [SELECT Status, JobType, CompletedDate FROM AsyncApexJob WHERE Id = :queueableId];
        Assert.areEqual('Completed', finished.Status, 'queueable completed');
        Assert.areEqual('Queueable', finished.JobType, 'queueable type after run');
        Assert.isNotNull(finished.CompletedDate, 'completed date');
        Assert.areEqual('Status', AsyncApexJob.Status.getDescribe().getName(), 'job status token');
        Assert.areEqual('JobType', AsyncApexJob.JobType.getDescribe().getName(), 'job type token');
    }

    @IsTest
    static void scheduledJobsExposeCronTrigger() {
        Test.startTest();
        Id triggerId = System.schedule('Setup nightly', '0 0 0 * * ?', new CoverageScheduler());
        List<CronTrigger> waiting = [
            SELECT Id, CronJobDetailId, State, NextFireTime, CronExpression
            FROM CronTrigger
            WHERE Id = :triggerId
        ];
        Assert.areEqual(1, waiting.size(), 'cron trigger row');
        Assert.areEqual('WAITING', waiting[0].State, 'waiting state');
        Assert.isNotNull(waiting[0].CronJobDetailId, 'detail id');
        Assert.isNotNull(waiting[0].NextFireTime, 'next fire');
        Assert.areEqual('0 0 0 * * ?', waiting[0].CronExpression, 'cron expression');

        Id detailId = waiting[0].CronJobDetailId;
        List<CronJobDetail> details = [SELECT Id, Name, JobType FROM CronJobDetail WHERE Id = :detailId];
        Assert.areEqual(1, details.size(), 'cron detail row');
        Assert.areEqual('Setup nightly', details[0].Name, 'scheduled name');

        List<AsyncApexJob> scheduled = [
            SELECT Status, JobType, CronTriggerId, ApexClassId
            FROM AsyncApexJob
            WHERE CronTriggerId = :triggerId
        ];
        Assert.areEqual(1, scheduled.size(), 'scheduled apex job');
        Assert.areEqual('ScheduledApex', scheduled[0].JobType, 'scheduled type');
        Assert.areEqual('Queued', scheduled[0].Status, 'scheduled queued');
        Test.stopTest();

        CronTrigger fired = [SELECT State, NextFireTime, PreviousFireTime, TimesTriggered FROM CronTrigger WHERE Id = :triggerId];
        Assert.areEqual('WAITING', fired.State, 'trigger stays waiting in tests');
        Assert.isNull(fired.PreviousFireTime, 'previous fire');
        Assert.isNotNull(fired.NextFireTime, 'next fire kept');
        Assert.areEqual(0, fired.TimesTriggered, 'not counted as triggered');
        AsyncApexJob done = [SELECT Status FROM AsyncApexJob WHERE CronTriggerId = :triggerId];
        Assert.areEqual('Completed', done.Status, 'scheduled completed');
        Assert.areEqual('CronJobDetailId', CronTrigger.CronJobDetailId.getDescribe().getName(), 'detail token');
        Assert.areEqual('State', CronTrigger.State.getDescribe().getName(), 'state token');
    }
}
