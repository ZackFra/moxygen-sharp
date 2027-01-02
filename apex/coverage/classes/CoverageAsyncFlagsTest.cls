@IsTest
private class CoverageAsyncFlagsTest {
    @IsTest
    static void flagsAreFalseOutsideJobs() {
        Assert.isFalse(System.isBatch(), 'batch outside');
        Assert.isFalse(System.isFuture(), 'future outside');
        Assert.isFalse(System.isQueueable(), 'queueable outside');
        Assert.isFalse(System.isScheduled(), 'scheduled outside');

        CoverageAsyncFlagQueueable queued = new CoverageAsyncFlagQueueable('queued-before');
        Assert.areEqual('false,false,false,false', CoverageAsyncFlagStore.recorded('queued-before:ctor'), 'queueable constructor');
        CoverageAsyncFlagScheduled scheduled = new CoverageAsyncFlagScheduled('scheduled-before');
        Assert.areEqual('false,false,false,false', CoverageAsyncFlagStore.recorded('scheduled-before:ctor'), 'scheduled constructor');

        Test.startTest();
        System.enqueueJob(queued);
        CoverageAsyncFlagFuture.record('future-before');
        Database.executeBatch(new CoverageAsyncFlagBatch('batch-before'));
        System.schedule('Async flags later', '0 0 0 * * ?', scheduled);
        Assert.isFalse(System.isBatch(), 'batch still queued');
        Assert.isFalse(System.isFuture(), 'future still queued');
        Assert.isFalse(System.isQueueable(), 'queueable still queued');
        Assert.isFalse(System.isScheduled(), 'scheduled still queued');
        Test.stopTest();

        Assert.isFalse(System.isBatch(), 'batch after jobs');
        Assert.isFalse(System.isFuture(), 'future after jobs');
        Assert.isFalse(System.isQueueable(), 'queueable after jobs');
        Assert.isFalse(System.isScheduled(), 'scheduled after jobs');
    }

    @IsTest
    static void queueableSetsFlagDuringExecute() {
        Test.startTest();
        System.enqueueJob(new CoverageAsyncFlagQueueable('queueable-run'));
        Test.stopTest();

        Assert.areEqual('false,false,true,false', CoverageAsyncFlagStore.recorded('queueable-run:execute'), 'queueable execute');
        Assert.isFalse(System.isQueueable(), 'queueable restored');
    }

    @IsTest
    static void futureSetsFlagDuringMethod() {
        Test.startTest();
        CoverageAsyncFlagFuture.record('future-run');
        Test.stopTest();

        Assert.areEqual('false,true,false,false', CoverageAsyncFlagStore.recorded('future-run'), 'future method');
        Assert.isFalse(System.isFuture(), 'future restored');
    }

    @IsTest
    static void batchSetsFlagDuringStartExecuteFinish() {
        insert new Account(Name = 'AsyncFlagBatch');
        Test.startTest();
        Database.executeBatch(new CoverageAsyncFlagBatch('batch-run'));
        Test.stopTest();

        Assert.areEqual('true,false,false,false', CoverageAsyncFlagStore.recorded('batch-run:start'), 'batch start');
        Assert.areEqual('true,false,false,false', CoverageAsyncFlagStore.recorded('batch-run:execute'), 'batch execute');
        Assert.areEqual('true,false,false,false', CoverageAsyncFlagStore.recorded('batch-run:finish'), 'batch finish');
        Assert.isFalse(System.isBatch(), 'batch restored');
    }

    @IsTest
    static void scheduledSetsFlagDuringExecute() {
        Test.startTest();
        System.schedule('Async flags now', '0 0 0 * * ?', new CoverageAsyncFlagScheduled('scheduled-run'));
        Test.stopTest();

        Assert.areEqual('false,false,false,true', CoverageAsyncFlagStore.recorded('scheduled-run:execute'), 'scheduled execute');
        Assert.isFalse(System.isScheduled(), 'scheduled restored');
    }

    @IsTest
    static void chainedQueueableRestoresParentFlag() {
        Test.startTest();
        AsyncOptions options = new AsyncOptions();
        options.MaximumQueueableStackDepth = 2;
        System.enqueueJob(new CoverageAsyncFlagQueueable('queueable-chain', true), options);
        Test.stopTest();

        Assert.areEqual('false,false,true,false', CoverageAsyncFlagStore.recorded('queueable-chain:execute'), 'parent execute');
        Assert.areEqual('false,false,true,false', CoverageAsyncFlagStore.recorded('queueable-chain:child:ctor'), 'child constructed in parent');
        Assert.areEqual('false,false,true,false', CoverageAsyncFlagStore.recorded('queueable-chain:afterEnqueue'), 'parent after enqueue');
        Assert.areEqual('false,false,true,false', CoverageAsyncFlagStore.recorded('queueable-chain:child:execute'), 'child execute');
        Assert.isFalse(System.isQueueable(), 'queueable restored after chain');
    }

    @IsTest
    static void sequentialJobsRestorePreviousFlag() {
        insert new Account(Name = 'AsyncFlagBatch');
        Test.startTest();
        System.enqueueJob(new CoverageAsyncFlagQueueable('seq-queueable'));
        CoverageAsyncFlagFuture.record('seq-future');
        Database.executeBatch(new CoverageAsyncFlagBatch('seq-batch', true));
        System.schedule('Async flags sequence', '0 0 0 * * ?', new CoverageAsyncFlagScheduled('seq-scheduled', 'queueable'));
        Test.stopTest();

        Assert.areEqual('false,false,true,false', CoverageAsyncFlagStore.recorded('seq-queueable:execute'), 'first queueable');
        Assert.areEqual('false,true,false,false', CoverageAsyncFlagStore.recorded('seq-future'), 'future after queueable');
        Assert.areEqual('true,false,false,false', CoverageAsyncFlagStore.recorded('seq-batch:execute'), 'batch after future');
        Assert.areEqual('true,false,false,false', CoverageAsyncFlagStore.recorded('seq-batch:afterEnqueue'), 'batch still batch after enqueue');
        Assert.areEqual('false,false,true,false', CoverageAsyncFlagStore.recorded('seq-batch:fromBatch:execute'), 'queueable after batch');
        Assert.areEqual('false,false,false,true', CoverageAsyncFlagStore.recorded('seq-scheduled:execute'), 'scheduled after queueable');
        Assert.areEqual('false,false,false,true', CoverageAsyncFlagStore.recorded('seq-scheduled:afterEnqueue'), 'scheduled still scheduled after enqueue');
        Assert.areEqual(0, [SELECT COUNT() FROM Task WHERE Subject = 'seq-scheduled:fromScheduled:execute'], 'queueable from a scheduled job stays queued');
        Assert.isFalse(System.isBatch(), 'batch restored after sequence');
        Assert.isFalse(System.isFuture(), 'future restored after sequence');
        Assert.isFalse(System.isQueueable(), 'queueable restored after sequence');
        Assert.isFalse(System.isScheduled(), 'scheduled restored after sequence');
    }

    @IsTest
    static void scheduledBatchStaysQueued() {
        insert new Account(Name = 'AsyncFlagBatch');
        Test.startTest();
        System.schedule('Async flags batch', '0 0 0 * * ?', new CoverageAsyncFlagScheduled('scheduled-batch', 'batch'));
        Test.stopTest();

        Assert.areEqual('false,false,false,true', CoverageAsyncFlagStore.recorded('scheduled-batch:execute'), 'scheduled execute');
        Assert.areEqual('false,false,false,true', CoverageAsyncFlagStore.recorded('scheduled-batch:afterEnqueue'), 'scheduled after executeBatch');
        Assert.areEqual(0, [SELECT COUNT() FROM Task WHERE Subject = 'scheduled-batch:fromScheduled:start'], 'batch from a scheduled job stays queued');
        Assert.areEqual(1, [SELECT COUNT() FROM AsyncApexJob WHERE JobType = 'BatchApex' AND Status = 'Queued'], 'queued batch');
        Assert.isFalse(System.isScheduled(), 'scheduled restored');
        Assert.isFalse(System.isBatch(), 'batch restored');
    }
}
