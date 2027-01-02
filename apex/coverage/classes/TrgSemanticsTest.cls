@IsTest
private class TrgSemanticsTest {
    static TrgItem__c item(String name, String mode) {
        return new TrgItem__c(Name = name, Mode__c = mode, Note__c = 'orig');
    }

    static TrgItem__c saved(String name, String mode) {
        TrgItem__c row = item(name, mode);
        insert row;
        TrgItemLog.ops.clear();
        TrgItemLog.sizes.clear();
        return row;
    }

    static TrgItem__c load(Id id) {
        return [SELECT Id, Name, Mode__c, Note__c FROM TrgItem__c WHERE Id = :id];
    }

    static List<TrgItem__c> many(Integer n) {
        List<TrgItem__c> rows = new List<TrgItem__c>();
        for (Integer i = 0; i < n; i++) rows.add(item('r' + i, null));
        return rows;
    }

    @IsTest
    static void contextShapeAndOperationType() {
        TrgItemLog.reset();
        Assert.isFalse(Trigger.isExecuting);
        TrgItem__c row = item('a', null);
        insert row;
        update row;
        delete row;
        undelete row;
        Assert.areEqual('BEFORE_INSERT,AFTER_INSERT,BEFORE_UPDATE,AFTER_UPDATE,BEFORE_DELETE,AFTER_DELETE,AFTER_UNDELETE', String.join(TrgItemLog.ops, ','));
        Assert.areEqual('YNNN', TrgItemLog.shapes.get('BEFORE_INSERT'));
        Assert.areEqual('YYNN', TrgItemLog.shapes.get('AFTER_INSERT'));
        Assert.areEqual('YYYY', TrgItemLog.shapes.get('BEFORE_UPDATE'));
        Assert.areEqual('YYYY', TrgItemLog.shapes.get('AFTER_UPDATE'));
        Assert.areEqual('NNYY', TrgItemLog.shapes.get('BEFORE_DELETE'));
        Assert.areEqual('NNYY', TrgItemLog.shapes.get('AFTER_DELETE'));
        Assert.areEqual('YYNN', TrgItemLog.shapes.get('AFTER_UNDELETE'));
        Assert.isFalse(Trigger.isExecuting);
    }

    @IsTest
    static void partialUpdateSeesMergedRecord() {
        TrgItemLog.reset();
        TrgItem__c row = saved('a', null);
        update new TrgItem__c(Id = row.Id, Note__c = 'next');
        Assert.areEqual('a|next', TrgItemLog.seen.get('BEFORE_UPDATE'));
        Assert.areEqual('a|orig', TrgItemLog.seenOld.get('BEFORE_UPDATE'));
        Assert.areEqual('a|next', TrgItemLog.seen.get('AFTER_UPDATE'));
        Assert.areEqual('a|orig', TrgItemLog.seenOld.get('AFTER_UPDATE'));
    }

    @IsTest
    static void partialUpsertSeesMergedRecord() {
        TrgItemLog.reset();
        TrgItem__c row = saved('a', null);
        upsert new TrgItem__c(Id = row.Id, Note__c = 'next');
        Assert.areEqual('a|next', TrgItemLog.seen.get('BEFORE_UPDATE'));
        Assert.areEqual('a|orig', TrgItemLog.seenOld.get('AFTER_UPDATE'));
    }

    @IsTest
    static void beforeChangesReachAfter() {
        TrgItemLog.reset();
        TrgItem__c row = saved('a', 'stamp');
        Assert.areEqual('a|stamped', TrgItemLog.seen.get('AFTER_INSERT'));
        update new TrgItem__c(Id = row.Id, Note__c = 'other');
        Assert.areEqual('a|stamped', TrgItemLog.seen.get('AFTER_UPDATE'));
        Assert.areEqual('stamped', load(row.Id).Note__c);
    }

    @IsTest
    static void deleteAndUndeleteSeeFullRecord() {
        TrgItemLog.reset();
        TrgItem__c row = saved('a', null);
        delete new TrgItem__c(Id = row.Id);
        Assert.areEqual('a|orig', TrgItemLog.seen.get('BEFORE_DELETE'));
        Assert.areEqual('a|orig', TrgItemLog.seen.get('AFTER_DELETE'));
        TrgItem__c stub = new TrgItem__c(Id = row.Id);
        Database.UndeleteResult result = Database.undelete(stub);
        Assert.isTrue(result.isSuccess());
        Assert.areEqual('a|orig', TrgItemLog.seen.get('AFTER_UNDELETE'));
    }

    @IsTest
    static void chunksOver200() {
        TrgItemLog.reset();
        List<TrgItem__c> rows = many(450);
        insert rows;
        Assert.areEqual('200,200,200,200,50,50', String.join(TrgItemLog.sizes, ','));
        Assert.areEqual('BEFORE_INSERT,AFTER_INSERT,BEFORE_INSERT', TrgItemLog.ops[0] + ',' + TrgItemLog.ops[1] + ',' + TrgItemLog.ops[2]);
        TrgItemLog.sizes.clear();
        update rows;
        Assert.areEqual(6, TrgItemLog.sizes.size());
        TrgItemLog.sizes.clear();
        delete rows;
        Assert.areEqual('450,450', String.join(TrgItemLog.sizes, ','));
        TrgItemLog.sizes.clear();
        undelete rows;
        Assert.areEqual('450', String.join(TrgItemLog.sizes, ','));
    }

    @IsTest
    static void readOnlyContexts() {
        TrgItemLog.reset();
        for (String op : new List<String>{ 'AFTER_INSERT', 'BEFORE_UPDATE', 'AFTER_UPDATE', 'BEFORE_DELETE', 'AFTER_DELETE', 'AFTER_UNDELETE' }) {
            TrgItem__c row = item('a', 'write:' + op);
            if (op != 'AFTER_INSERT') insert row;
            if (op == 'AFTER_UNDELETE') delete row;
            String message = 'none';
            try {
                if (op == 'AFTER_INSERT') insert row;
                else if (op.endsWith('_UPDATE')) update row;
                else if (op.endsWith('_DELETE')) delete row;
                else undelete row;
            } catch (DmlException e) {
                message = e.getMessage();
            }
            Assert.isTrue(message.contains('System.FinalException: Record is read-only'), op + ': ' + message);
            Assert.isNull(TrgItemLog.readOnlyError, op);
            row.Note__c = 'caller can still write';
            if (op == 'AFTER_UPDATE') Assert.areEqual('orig', load(row.Id).Note__c);
        }
    }

    static String route(TriggerOperation op) {
        switch on op {
            when BEFORE_INSERT, AFTER_INSERT { return 'insert'; }
            when AFTER_UNDELETE { return 'undelete'; }
            when else { return 'other'; }
        }
    }

    @IsTest
    static void switchOnOperationType() {
        Assert.areEqual('insert', route(TriggerOperation.AFTER_INSERT));
        Assert.areEqual('undelete', route(TriggerOperation.AFTER_UNDELETE));
        Assert.areEqual('other', route(TriggerOperation.BEFORE_DELETE));
    }

    @IsTest
    static void masterRecordIdExists() {
        Account a = new Account(Name = 'a');
        Contact c = new Contact(LastName = 'c');
        Lead l = new Lead(LastName = 'l', Company = 'co');
        insert a;
        insert c;
        insert l;
        Assert.isNull([SELECT MasterRecordId FROM Account WHERE Id = :a.Id].MasterRecordId);
        Assert.isNull([SELECT MasterRecordId FROM Contact WHERE Id = :c.Id].MasterRecordId);
        Assert.isNull([SELECT MasterRecordId FROM Lead WHERE Id = :l.Id].MasterRecordId);
    }

    static void checkPartial(List<Database.SaveResult> results, String message) {
        Assert.areEqual(3, results.size());
        Assert.isTrue(results[0].isSuccess());
        Assert.isFalse(results[1].isSuccess());
        Assert.isTrue(results[2].isSuccess());
        Assert.areEqual(message, results[1].getErrors()[0].getMessage());
        Assert.areEqual(StatusCode.FIELD_CUSTOM_VALIDATION_EXCEPTION, results[1].getErrors()[0].getStatusCode());
    }

    @IsTest
    static void partialInsertBeforeError() {
        TrgItemLog.reset();
        List<TrgItem__c> rows = new List<TrgItem__c>{ item('a', null), item('b', 'err:BEFORE_INSERT'), item('c', null) };
        List<Database.SaveResult> results = Database.insert(rows, false);
        checkPartial(results, 'record rejected');
        Assert.isNull(rows[1].Id);
        Assert.areEqual(2, [SELECT COUNT() FROM TrgItem__c]);
        Assert.areEqual(2, TrgItemLog.sizes[1]);
    }

    @IsTest
    static void partialInsertAfterFieldError() {
        TrgItemLog.reset();
        List<TrgItem__c> rows = new List<TrgItem__c>{ item('a', null), item('b', 'ferr:AFTER_INSERT'), item('c', null) };
        List<Database.SaveResult> results = Database.insert(rows, false);
        checkPartial(results, 'field rejected');
        Assert.areEqual('Note__c', results[1].getErrors()[0].getFields()[0]);
        Assert.isNull(rows[1].Id);
        Assert.areEqual(rows[2].Id, results[2].getId());
        Assert.areEqual('c', load(rows[2].Id).Name);
        Assert.areEqual(2, [SELECT COUNT() FROM TrgItem__c]);
    }

    @IsTest
    static void partialUpdateErrors() {
        TrgItemLog.reset();
        List<TrgItem__c> rows = new List<TrgItem__c>{ item('a', null), item('b', 'terr:BEFORE_UPDATE'), item('c', null), item('d', 'serr:AFTER_UPDATE') };
        insert rows;
        for (TrgItem__c row : rows) row.Note__c = 'changed';
        List<Database.SaveResult> results = Database.update(rows, false);
        Assert.isTrue(results[0].isSuccess());
        Assert.areEqual('Name', results[1].getErrors()[0].getFields()[0]);
        Assert.isTrue(results[2].isSuccess());
        Assert.areEqual('Mode__c', results[3].getErrors()[0].getFields()[0]);
        Assert.areEqual('changed', load(rows[0].Id).Note__c);
        Assert.areEqual('orig', load(rows[1].Id).Note__c);
        Assert.areEqual('orig', load(rows[3].Id).Note__c);
    }

    @IsTest
    static void partialDeleteAndUndelete() {
        TrgItemLog.reset();
        List<TrgItem__c> rows = new List<TrgItem__c>{ item('a', null), item('b', 'err:BEFORE_DELETE'), item('c', 'err:AFTER_DELETE'), item('d', 'err:AFTER_UNDELETE') };
        insert rows;
        List<Database.DeleteResult> deleted = Database.delete(rows, false);
        Assert.isTrue(deleted[0].isSuccess());
        Assert.isFalse(deleted[1].isSuccess());
        Assert.isFalse(deleted[2].isSuccess());
        Assert.isTrue(deleted[3].isSuccess());
        Assert.areEqual(2, [SELECT COUNT() FROM TrgItem__c]);
        List<Database.UndeleteResult> restored = Database.undelete(new List<TrgItem__c>{ rows[0], rows[3] }, false);
        Assert.isTrue(restored[0].isSuccess());
        Assert.isFalse(restored[1].isSuccess());
        Assert.areEqual(3, [SELECT COUNT() FROM TrgItem__c]);
    }

    @IsTest
    static void allOrNoneErrorDetails() {
        TrgItemLog.reset();
        try {
            insert new List<TrgItem__c>{ item('a', null), item('b', 'ferr:BEFORE_INSERT') };
            Assert.fail('expected failure');
        } catch (DmlException e) {
            Assert.areEqual(1, e.getDmlIndex(0));
            Assert.areEqual('field rejected', e.getDmlMessage(0));
            Assert.areEqual(StatusCode.FIELD_CUSTOM_VALIDATION_EXCEPTION, e.getDmlType(0));
            Assert.areEqual('Note__c', e.getDmlFieldNames(0)[0]);
        }
        Assert.areEqual(0, [SELECT COUNT() FROM TrgItem__c]);
    }

    @IsTest
    static void exceptionRollsBackAllChunks() {
        TrgItemLog.reset();
        List<TrgItem__c> rows = many(250);
        rows[240].Mode__c = 'boom:AFTER_INSERT';
        List<Database.SaveResult> results = Database.insert(rows, false);
        Assert.isTrue(results[199].isSuccess());
        Database.Error error = results[200].getErrors()[0];
        Assert.isTrue(error.getMessage().contains('kaboom'), error.getMessage());
        Assert.isTrue(error.getMessage().contains('TrgItemTrigger'), error.getMessage());
        Assert.areEqual(StatusCode.CANNOT_INSERT_UPDATE_ACTIVATE_ENTITY, error.getStatusCode());
        Assert.areEqual(200, [SELECT COUNT() FROM TrgItem__c]);
        Integer parents = [SELECT COUNT() FROM TrgParent__c];
        List<TrgItem__c> again = many(250);
        again[240].Mode__c = 'boom:AFTER_INSERT';
        try {
            insert again;
            Assert.fail('expected failure');
        } catch (DmlException e) {
            Assert.isTrue(e.getMessage().contains('kaboom'), e.getMessage());
            Assert.areEqual(StatusCode.CANNOT_INSERT_UPDATE_ACTIVATE_ENTITY, e.getDmlType(0));
        }
        Assert.areEqual(200, [SELECT COUNT() FROM TrgItem__c]);
        Assert.areEqual(parents, [SELECT COUNT() FROM TrgParent__c]);
    }

    @IsTest
    static void exceptionRollsBackUndelete() {
        TrgItemLog.reset();
        TrgItem__c row = saved('a', 'npe:AFTER_UNDELETE');
        delete row;
        try {
            undelete row;
            Assert.fail('expected failure');
        } catch (DmlException e) {
            Assert.isTrue(e.getMessage().contains('NullPointerException'), e.getMessage());
        }
        Assert.areEqual(0, [SELECT COUNT() FROM TrgItem__c]);
    }

    @IsTest
    static void recursionLimit() {
        TrgItemLog.reset();
        TrgItem__c row = saved('a', 'recurse');
        try {
            update new TrgItem__c(Id = row.Id, Note__c = 'go');
            Assert.fail('expected failure');
        } catch (DmlException e) {
            Assert.isTrue(e.getMessage().contains('maximum trigger depth exceeded'), e.getMessage());
        }
        Assert.areEqual(16, TrgItemLog.maxDepth);
        Assert.areEqual('orig', load(row.Id).Note__c);
    }

    @IsTest
    static void duplicateIdsRejected() {
        TrgItemLog.reset();
        TrgParent__c parent = new TrgParent__c(Name = 'p');
        insert parent;
        List<TrgParent__c> dupes = new List<TrgParent__c>{ new TrgParent__c(Id = parent.Id, Note__c = '1'), new TrgParent__c(Id = parent.Id, Note__c = '2') };
        Integer failures = 0;
        try { update dupes; } catch (ListException e) { failures++; }
        try { Database.update(dupes, false); } catch (ListException e) { failures++; }
        try { upsert dupes; } catch (ListException e) { failures++; }
        try { delete dupes; } catch (ListException e) { failures++; }
        Assert.areEqual(4, failures);
        Assert.isNull([SELECT Note__c FROM TrgParent__c].Note__c);
    }

    @IsTest
    static void masterDetailRequired() {
        TrgItemLog.reset();
        Database.SaveResult result = Database.insert(new TrgChild__c(Name = 'orphan'), false);
        Assert.isFalse(result.isSuccess());
        Assert.areEqual(StatusCode.REQUIRED_FIELD_MISSING, result.getErrors()[0].getStatusCode());
        Assert.areEqual('Master__c', result.getErrors()[0].getFields()[0]);
        try {
            insert new TrgChild__c(Name = 'orphan');
            Assert.fail('expected failure');
        } catch (DmlException e) {
            Assert.areEqual(StatusCode.REQUIRED_FIELD_MISSING, e.getDmlType(0));
        }
    }

    @IsTest
    static void restrictedDelete() {
        TrgItemLog.reset();
        TrgParent__c held = new TrgParent__c(Name = 'held');
        TrgParent__c free = new TrgParent__c(Name = 'free');
        insert new List<TrgParent__c>{ held, free };
        TrgRef__c ref = new TrgRef__c(Name = 'r', Guard__c = held.Id);
        insert ref;
        try {
            delete new List<TrgParent__c>{ free, held };
            Assert.fail('expected failure');
        } catch (DmlException e) {
            Assert.areEqual(StatusCode.DELETE_FAILED, e.getDmlType(0));
            Assert.areEqual(1, e.getDmlIndex(0));
        }
        Assert.areEqual(2, [SELECT COUNT() FROM TrgParent__c]);
        List<Database.DeleteResult> results = Database.delete(new List<TrgParent__c>{ held, free }, false);
        Assert.isFalse(results[0].isSuccess());
        Assert.areEqual(StatusCode.DELETE_FAILED, results[0].getErrors()[0].getStatusCode());
        Assert.isTrue(results[1].isSuccess());
        delete ref;
        delete held;
        Assert.areEqual(0, [SELECT COUNT() FROM TrgParent__c]);
    }

    @IsTest
    static void lookupsClearedOnParentDelete() {
        TrgItemLog.reset();
        TrgParent__c parent = new TrgParent__c(Name = 'p');
        insert parent;
        TrgRef__c ref = new TrgRef__c(Name = 'r', Loose__c = parent.Id, Plain__c = parent.Id);
        insert ref;
        insert new TrgChild__c(Name = 'c', Master__c = parent.Id);
        delete parent;
        TrgRef__c after = [SELECT Loose__c, Plain__c FROM TrgRef__c WHERE Id = :ref.Id];
        Assert.isNull(after.Loose__c);
        Assert.isNull(after.Plain__c);
        Assert.areEqual(0, [SELECT COUNT() FROM TrgChild__c]);
        undelete parent;
        Assert.areEqual(parent.Id, [SELECT Loose__c FROM TrgRef__c WHERE Id = :ref.Id].Loose__c);
    }
}
