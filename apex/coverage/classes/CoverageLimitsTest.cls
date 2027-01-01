@IsTest
private class CoverageLimitsTest {
    @IsTest
    static void countersStayReadableAndReset() {
        insert new Task(Subject = 'Readable', Status = 'Not Started');
        List<Task> rows = [SELECT Id FROM Task];
        Assert.isTrue(Limits.getQueries() > 0, 'queries counted');
        Assert.isTrue(Limits.getQueryRows() > 0, 'query rows counted');
        Assert.isTrue(Limits.getDmlStatements() > 0, 'dml counted');
        Assert.isTrue(Limits.getDmlRows() > 0, 'dml rows counted');
        Assert.isTrue(Limits.getLimitQueries() > 0, 'query limit');
        Assert.isTrue(Limits.getLimitQueryRows() > 0, 'query row limit');
        Assert.isTrue(Limits.getLimitDmlStatements() > 0, 'dml limit');
        Assert.isTrue(Limits.getLimitDmlRows() > 0, 'dml row limit');
        Assert.isTrue(Limits.getLimitCallouts() > 0, 'callout limit');
        Assert.isTrue(Limits.getLimitSoslQueries() > 0, 'sosl limit');
        Assert.areEqual(0, Limits.getCpuTime(), 'cpu stays unmeasured');
        Assert.areEqual(0, Limits.getHeapSize(), 'heap stays unmeasured');

        Test.startTest();
        Assert.areEqual(0, Limits.getQueries(), 'startTest resets queries');
        Assert.areEqual(0, Limits.getQueryRows(), 'startTest resets query rows');
        Assert.areEqual(0, Limits.getDmlStatements(), 'startTest resets dml');
        Assert.areEqual(0, Limits.getDmlRows(), 'startTest resets dml rows');
        Assert.areEqual(0, Limits.getCallouts(), 'startTest resets callouts');
        Assert.areEqual(0, Limits.getSoslQueries(), 'startTest resets sosl');
        Assert.areEqual(0, Limits.getFutureCalls(), 'startTest resets futures');
        Test.stopTest();
    }

    @IsTest
    static void futureCallsAreCountedWhenEnqueued() {
        Test.startTest();
        CoverageFuture.renameAccount('Missing Future');
        Assert.areEqual(1, Limits.getFutureCalls(), 'future counted on enqueue');
        CoverageFuture.renameAccount('Missing Future');
        Assert.areEqual(2, Limits.getFutureCalls(), 'second future counted');
        Test.stopTest();
    }

    @IsTest
    static void soqlQueriesThrowWhenExceeded() {
        Test.startTest();
        for (Integer i = 0; i < Limits.getLimitQueries(); i++) {
            List<Task> rows = [SELECT Id FROM Task LIMIT 1];
        }
        Assert.areEqual(Limits.getLimitQueries(), Limits.getQueries(), 'query limit reached');
        Boolean thrown = false;
        try {
            List<Task> extra = [SELECT Id FROM Task LIMIT 1];
        } catch (LimitException error) {
            thrown = true;
            Assert.isTrue(error.getMessage().contains('SOQL queries'), 'query exception');
        }
        Assert.isTrue(thrown, 'query limit throws');
        Test.stopTest();
    }

    @IsTest
    static void queryRowsThrowWhenExceeded() {
        insertTasks(Limits.getLimitQueryRows() + 1);
        Test.startTest();
        Boolean thrown = false;
        try {
            List<Task> rows = [SELECT Id FROM Task];
        } catch (LimitException error) {
            thrown = true;
            Assert.isTrue(error.getMessage().contains('query rows'), 'query row exception');
        }
        Assert.isTrue(thrown, 'query row limit throws');
        Test.stopTest();
    }

    @IsTest
    static void dmlStatementsThrowWhenExceeded() {
        Test.startTest();
        for (Integer i = 0; i < Limits.getLimitDmlStatements(); i++) {
            insert new Task(Subject = 'Dml ' + i, Status = 'Not Started');
        }
        Assert.areEqual(Limits.getLimitDmlStatements(), Limits.getDmlStatements(), 'dml limit reached');
        Boolean thrown = false;
        try {
            insert new Task(Subject = 'Dml extra', Status = 'Not Started');
        } catch (LimitException error) {
            thrown = true;
            Assert.isTrue(error.getMessage().contains('DML statements'), 'dml exception');
        }
        Assert.isTrue(thrown, 'dml statement limit throws');
        Test.stopTest();
    }

    @IsTest
    static void dmlRowsThrowWhenExceeded() {
        Test.startTest();
        List<Task> rows = new List<Task>();
        for (Integer i = 0; i < Limits.getLimitDmlRows() + 1; i++) {
            rows.add(new Task(Subject = 'Row ' + i, Status = 'Not Started'));
        }
        Boolean thrown = false;
        try {
            insert rows;
        } catch (LimitException error) {
            thrown = true;
            Assert.isTrue(error.getMessage().contains('DML rows'), 'dml row exception');
        }
        Assert.isTrue(thrown, 'dml row limit throws');
        Assert.areEqual(0, [SELECT Id FROM Task].size(), 'over-limit dml did not write');
        Test.stopTest();
    }

    @IsTest
    static void calloutsThrowWhenExceeded() {
        Test.setMock(HttpCalloutMock.class, new CoverageCalloutMock());
        Test.startTest();
        for (Integer i = 0; i < Limits.getLimitCallouts(); i++) {
            CoverageDesk.fetchBody();
        }
        Assert.areEqual(Limits.getLimitCallouts(), Limits.getCallouts(), 'callout limit reached');
        Boolean thrown = false;
        try {
            CoverageDesk.fetchBody();
        } catch (LimitException error) {
            thrown = true;
            Assert.isTrue(error.getMessage().contains('callouts'), 'callout exception');
        }
        Assert.isTrue(thrown, 'callout limit throws');
        Test.stopTest();
    }

    @IsTest
    static void soslQueriesThrowWhenExceeded() {
        Test.startTest();
        for (Integer i = 0; i < Limits.getLimitSoslQueries(); i++) {
            List<List<SObject>> found = [FIND 'LimitProbe' IN ALL FIELDS RETURNING Task(Id)];
        }
        Assert.areEqual(Limits.getLimitSoslQueries(), Limits.getSoslQueries(), 'sosl limit reached');
        Boolean thrown = false;
        try {
            List<List<SObject>> extra = [FIND 'LimitProbe' IN ALL FIELDS RETURNING Task(Id)];
        } catch (LimitException error) {
            thrown = true;
            Assert.isTrue(error.getMessage().contains('SOSL queries'), 'sosl exception');
        }
        Assert.isTrue(thrown, 'sosl limit throws');
        Test.stopTest();
    }

    static void insertTasks(Integer total) {
        Integer inserted = 0;
        while (inserted < total) {
            Integer batchSize = Math.min(Limits.getLimitDmlRows(), total - inserted);
            List<Task> rows = new List<Task>();
            for (Integer i = 0; i < batchSize; i++) {
                rows.add(new Task(Subject = 'QueryRow ' + (inserted + i), Status = 'Not Started'));
            }
            insert rows;
            inserted += batchSize;
            if (inserted < total) {
                Test.startTest();
            }
        }
    }
}
