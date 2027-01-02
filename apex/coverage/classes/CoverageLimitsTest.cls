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
        Assert.isTrue(Limits.getHeapSize() > 0, 'heap is estimated');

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
        String failure = Limits.moxygenLimitFailure(new Exceed(0));
        Assert.isNotNull(failure, 'query limit throws');
        Assert.isTrue(failure.contains('SOQL queries'), 'query exception');
        Test.stopTest();
    }

    @IsTest
    static void queryRowsThrowWhenExceeded() {
        // The query row limit is cumulative, so repeated reads of a small set reach it.
        Integer batchSize = 1000;
        List<Contact> seeded = new List<Contact>();
        for (Integer i = 0; i < batchSize; i++) {
            seeded.add(new Contact(LastName = 'QueryRow ' + i));
        }
        insert seeded;
        Test.startTest();
        Integer allowed = Limits.getLimitQueryRows() / batchSize;
        for (Integer i = 0; i < allowed; i++) {
            List<Contact> rows = [SELECT Id FROM Contact];
        }
        Assert.areEqual(allowed * batchSize, Limits.getQueryRows(), 'query rows accumulate');
        String failure = Limits.moxygenLimitFailure(new Exceed(1));
        Assert.isNotNull(failure, 'query row limit throws');
        Assert.isTrue(failure.contains('query rows'), 'query row exception');
        Test.stopTest();
    }

    @IsTest
    static void dmlStatementsThrowWhenExceeded() {
        Test.startTest();
        for (Integer i = 0; i < Limits.getLimitDmlStatements(); i++) {
            insert new Task(Subject = 'Dml ' + i, Status = 'Not Started');
        }
        Assert.areEqual(Limits.getLimitDmlStatements(), Limits.getDmlStatements(), 'dml limit reached');
        String failure = Limits.moxygenLimitFailure(new Exceed(2));
        Assert.isNotNull(failure, 'dml statement limit throws');
        Assert.isTrue(failure.contains('DML statements'), 'dml exception');
        Test.stopTest();
    }

    @IsTest
    static void dmlRowsThrowWhenExceeded() {
        Test.startTest();
        String failure = Limits.moxygenLimitFailure(new Exceed(3));
        Assert.isNotNull(failure, 'dml row limit throws');
        Assert.isTrue(failure.contains('DML rows'), 'dml row exception');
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
        String failure = Limits.moxygenLimitFailure(new Exceed(4));
        Assert.isNotNull(failure, 'callout limit throws');
        Assert.isTrue(failure.contains('callouts'), 'callout exception');
        Test.stopTest();
    }

    @IsTest
    static void soslQueriesThrowWhenExceeded() {
        Test.startTest();
        for (Integer i = 0; i < Limits.getLimitSoslQueries(); i++) {
            List<List<SObject>> found = [FIND 'LimitProbe' IN ALL FIELDS RETURNING Task(Id)];
        }
        Assert.areEqual(Limits.getLimitSoslQueries(), Limits.getSoslQueries(), 'sosl limit reached');
        String failure = Limits.moxygenLimitFailure(new Exceed(5));
        Assert.isNotNull(failure, 'sosl limit throws');
        Assert.isTrue(failure.contains('SOSL queries'), 'sosl exception');
        Test.stopTest();
    }

    class Exceed implements Callable {
        Integer which;
        Exceed(Integer which) { this.which = which; }
        public Object call(String action, Map<String, Object> args) {
            if (which == 0) exceed0();
            if (which == 1) exceed1();
            if (which == 2) exceed2();
            if (which == 3) exceed3();
            if (which == 4) exceed4();
            if (which == 5) exceed5();
            return null;
        }
    }

    static void exceed0() {
        List<Task> extra = [SELECT Id FROM Task LIMIT 1];
    }

    static void exceed1() {
        List<Contact> rows = [SELECT Id FROM Contact];
    }

    static void exceed2() {
        insert new Task(Subject = 'Dml extra', Status = 'Not Started');
    }

    static void exceed3() {
        List<Task> rows = new List<Task>();
        for (Integer i = 0; i < Limits.getLimitDmlRows() + 1; i++) {
            rows.add(new Task(Subject = 'Row ' + i, Status = 'Not Started'));
        }
        insert rows;
    }

    static void exceed4() {
        CoverageDesk.fetchBody();
    }

    static void exceed5() {
        List<List<SObject>> extra = [FIND 'LimitProbe' IN ALL FIELDS RETURNING Task(Id)];
    }
}
