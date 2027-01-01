@IsTest
private class CoverageDeskTest {
    @IsTest
    static void triggerDefaultsAndFollowsInsert() {
        Account created = CoverageDesk.createAccount(null);
        Assert.areEqual('Unnamed', created.Name, 'before insert default');
        List<Task> tasks = [SELECT Id, Subject, WhatId FROM Task WHERE WhatId = :created.Id];
        Assert.areEqual(1, tasks.size(), 'after insert task');
        Assert.areEqual('Created Unnamed', tasks[0].Subject, 'task subject');
    }

    @IsTest
    static void triggerRejectsName() {
        Boolean failed = false;
        try {
            CoverageDesk.createAccount('Reject');
        } catch (DmlException error) {
            failed = true;
        }
        Assert.isTrue(failed, 'addError stops insert');
        Assert.areEqual(0, [SELECT Id FROM Account WHERE Name = 'Reject'].size(), 'record rolled back');
    }

    @IsTest
    static void triggerSeesPreviousName() {
        Account created = CoverageDesk.createAccount('Acme');
        created.Description = 'Changed';
        update created;
        Account unchanged = [SELECT Description FROM Account WHERE Id = :created.Id];
        Assert.areEqual('Unchanged', unchanged.Description, 'same name keeps description');

        created.Name = 'Beta';
        created.Description = 'Renamed';
        update created;
        Account renamed = [SELECT Name, Description FROM Account WHERE Id = :created.Id];
        Assert.areEqual('Renamed', renamed.Description, 'rename keeps caller description');
    }

    @IsTest
    static void deleteTriggerWritesTask() {
        Account created = CoverageDesk.createAccount('Gone');
        delete created;
        Assert.areEqual(1, [SELECT Id FROM Task WHERE Subject = 'Deleted Gone Triggered'].size(), 'after delete task');
    }

    @IsTest
    static void customInvoiceRoundTrip() {
        Invoice__c invoice = CoverageDesk.createInvoice('Open', 25);
        Invoice__c found = [SELECT Id, Name, Status__c, Amount__c FROM Invoice__c WHERE Id = :invoice.Id];
        Assert.areEqual('Open', found.Status__c, 'status');
        Assert.areEqual(25, found.Amount__c, 'amount');
        found.Status__c = 'Paid';
        update found;
        Invoice__c paid = [SELECT Status__c FROM Invoice__c WHERE Id = :invoice.Id];
        Assert.areEqual('Paid', paid.Status__c, 'updated status');
    }

    @IsTest
    static void calloutUsesMock() {
        Test.setMock(HttpCalloutMock.class, new CoverageCalloutMock());
        Assert.areEqual('coverage:https://example.com/coverage', CoverageDesk.fetchBody(), 'mock body');
    }

    @IsTest
    static void queueableRunsAtStopTest() {
        Test.startTest();
        System.enqueueJob(new CoverageQueueable());
        Assert.areEqual(0, [SELECT Id FROM Account WHERE Name = 'Queued Triggered'].size(), 'queued work waits');
        Test.stopTest();
        Assert.areEqual(1, [SELECT Id FROM Account WHERE Name = 'Queued Triggered'].size(), 'queueable inserted');
    }

    @IsTest
    static void batchUpdatesAccounts() {
        CoverageDesk.createAccount('Batch');
        Test.startTest();
        Database.executeBatch(new CoverageBatch());
        Test.stopTest();
        Account updated = [SELECT Phone FROM Account WHERE Name = 'Batch Triggered'];
        Assert.areEqual('Batched', updated.Phone, 'batch execute');
        Assert.areEqual(1, [SELECT Id FROM Task WHERE Subject = 'Batch finished'].size(), 'batch finish');
    }

    @IsTest
    static void savepointRollsBackInsert() {
        Savepoint checkpoint = Database.setSavepoint();
        insert new Account(Name = 'Temp');
        Assert.areEqual(1, [SELECT Id FROM Account WHERE Name = 'Temp Triggered'].size(), 'inserted');
        Database.rollback(checkpoint);
        Assert.areEqual(0, [SELECT Id FROM Account WHERE Name = 'Temp Triggered'].size(), 'rolled back');
    }

    @IsTest
    static void digestIsStable() {
        Assert.areEqual(CoverageDesk.digest('apex'), CoverageDesk.digest('apex'), 'same digest');
        Assert.areNotEqual(CoverageDesk.digest('apex'), CoverageDesk.digest('other'), 'different digest');
        Assert.areEqual(64, CoverageDesk.digest('apex').length(), 'sha-256 hex');
    }

    @IsTest
    static void timezoneAndLimitsAreReadable() {
        Assert.areEqual('America/Los_Angeles', UserInfo.getTimeZone().getID(), 'timezone');
        Assert.isTrue(Limits.getLimitQueries() > 0, 'query limit');
        Assert.isTrue(Limits.getLimitCpuTime() > 0, 'cpu limit');
    }
}
