@IsTest
private class CoverageValidationRuleTest {
    private static CoverageRule__c saved(Decimal amount, Decimal cap) {
        CoverageRule__c record = new CoverageRule__c(Name = 'Rule', Amount__c = amount, Limit__c = cap, Stage__c = 'Open');
        insert record;
        return record;
    }

    private static void assertRejected(Database.SaveResult result, String message) {
        Assert.isFalse(result.isSuccess(), 'expected rejection: ' + message);
        Assert.areEqual(message, result.getErrors()[0].getMessage(), 'rule message');
        Assert.areEqual(StatusCode.FIELD_CUSTOM_VALIDATION_EXCEPTION, result.getErrors()[0].getStatusCode(), 'rule status');
    }

    @IsTest
    static void insertFailureThrowsDmlException() {
        Boolean thrown = false;
        try {
            insert new CoverageRule__c(Name = 'Bad', Amount__c = -5);
        } catch (DmlException error) {
            thrown = true;
            Assert.isTrue(error.getMessage().contains('FIELD_CUSTOM_VALIDATION_EXCEPTION, Amount cannot be negative: [Amount__c]'), 'dml message');
            Assert.areEqual(1, error.getNumDml(), 'one failure');
            Assert.areEqual('Amount cannot be negative', error.getDmlMessage(0), 'dml rule message');
            Assert.areEqual(StatusCode.FIELD_CUSTOM_VALIDATION_EXCEPTION, error.getDmlType(0), 'dml type');
            Assert.areEqual('Amount__c', error.getDmlFieldNames(0)[0], 'dml field');
        }
        Assert.isTrue(thrown, 'insert rejected');
        Assert.areEqual(0, [SELECT Id FROM CoverageRule__c].size(), 'nothing saved');
    }

    @IsTest
    static void errorReportsDisplayField() {
        Database.SaveResult result = Database.insert(new CoverageRule__c(Name = 'Bad', Amount__c = -5), false);
        assertRejected(result, 'Amount cannot be negative');
        List<String> fields = result.getErrors()[0].getFields();
        Assert.areEqual(1, fields.size(), 'one field');
        Assert.areEqual('Amount__c', fields[0], 'display field');

        Database.SaveResult pageLevel = Database.insert(new CoverageRule__c(Name = 'Over', Amount__c = 20, Limit__c = 10), false);
        assertRejected(pageLevel, 'Amount exceeds limit');
        Assert.areEqual(0, pageLevel.getErrors()[0].getFields().size(), 'no display field');
    }

    @IsTest
    static void inactiveRuleIsIgnored() {
        CoverageRule__c record = saved(10, 100);
        Assert.isNotNull(record.Id, 'inactive TRUE rule does not block');
    }

    @IsTest
    static void updateUsesMergedRecord() {
        CoverageRule__c record = saved(10, 100);
        assertRejected(Database.update(new CoverageRule__c(Id = record.Id, Amount__c = 150), false), 'Amount exceeds limit');
        assertRejected(Database.update(new CoverageRule__c(Id = record.Id, Limit__c = 5), false), 'Amount exceeds limit');
        update new CoverageRule__c(Id = record.Id, Note__c = 'partial');
        CoverageRule__c stored = [SELECT Amount__c, Note__c FROM CoverageRule__c WHERE Id = :record.Id];
        Assert.areEqual(10, stored.Amount__c, 'amount kept');
        Assert.areEqual('partial', stored.Note__c, 'partial update saved');
    }

    @IsTest
    static void isNewOnlyOnInsert() {
        assertRejected(Database.insert(new CoverageRule__c(Name = 'New', Stage__c = 'Closed'), false), 'New records cannot be closed');
        CoverageRule__c record = saved(10, 100);
        update new CoverageRule__c(Id = record.Id, Stage__c = 'Closed');
    }

    @IsTest
    static void isChangedAndPriorValue() {
        CoverageRule__c record = saved(10, 100);
        update new CoverageRule__c(Id = record.Id, Amount__c = 10);
        update new CoverageRule__c(Id = record.Id, Amount__c = 20);
        assertRejected(Database.update(new CoverageRule__c(Id = record.Id, Amount__c = 15), false), 'Amount cannot decrease');
        update new CoverageRule__c(Id = record.Id, Stage__c = 'Closed');
        update new CoverageRule__c(Id = record.Id, Stage__c = 'Closed', Note__c = 'still closed');
        assertRejected(Database.update(new CoverageRule__c(Id = record.Id, Stage__c = 'Open'), false), 'Closed records cannot reopen');
    }

    @IsTest
    static void regexMatchesWholeValue() {
        insert new CoverageRule__c(Name = 'Good', Code__c = 'AB123');
        insert new CoverageRule__c(Name = 'Blank');
        assertRejected(Database.insert(new CoverageRule__c(Name = 'Bad', Code__c = 'ab123'), false), 'Code must look like AB123');
        assertRejected(Database.insert(new CoverageRule__c(Name = 'Long', Code__c = 'AB1234'), false), 'Code must look like AB123');
    }

    @IsTest
    static void rulesRunBetweenBeforeAndAfterTriggers() {
        CoverageRuleLog.afterCount = 0;
        assertRejected(Database.insert(new CoverageRule__c(Name = 'Break', Amount__c = 5, Note__c = 'break'), false), 'Amount cannot be negative');
        Assert.areEqual(0, CoverageRuleLog.afterCount, 'after insert skipped');
        CoverageRule__c repaired = new CoverageRule__c(Name = 'Fix', Amount__c = -5, Note__c = 'fix');
        insert repaired;
        Assert.areEqual(1, CoverageRuleLog.afterCount, 'after insert ran');
        assertRejected(Database.update(new CoverageRule__c(Id = repaired.Id, Note__c = 'break'), false), 'Amount cannot be negative');
        Assert.areEqual(1, CoverageRuleLog.afterCount, 'after update skipped');
    }

    @IsTest
    static void partialSuccessOnInsertAndUpdate() {
        CoverageRuleLog.afterCount = 0;
        List<CoverageRule__c> rows = new List<CoverageRule__c>{
            new CoverageRule__c(Name = 'One', Amount__c = 10),
            new CoverageRule__c(Name = 'Two', Amount__c = -1),
            new CoverageRule__c(Name = 'Three', Amount__c = 30)
        };
        List<Database.SaveResult> inserted = Database.insert(rows, false);
        Assert.isTrue(inserted[0].isSuccess(), 'first inserted');
        assertRejected(inserted[1], 'Amount cannot be negative');
        Assert.isTrue(inserted[2].isSuccess(), 'third inserted');
        Assert.areEqual(rows[2].Id, inserted[2].getId(), 'result order kept');
        Assert.areEqual(2, CoverageRuleLog.afterCount, 'after trigger sees accepted rows');

        List<Database.SaveResult> updated = Database.update(new List<CoverageRule__c>{
            new CoverageRule__c(Id = rows[0].Id, Amount__c = 5),
            new CoverageRule__c(Id = rows[2].Id, Amount__c = 40)
        }, false);
        assertRejected(updated[0], 'Amount cannot decrease');
        Assert.isTrue(updated[1].isSuccess(), 'second updated');
        Id thirdId = rows[2].Id;
        CoverageRule__c third = [SELECT Amount__c FROM CoverageRule__c WHERE Id = :thirdId];
        Assert.areEqual(40, third.Amount__c, 'update saved');
    }

    @IsTest
    static void allOrNoneRollsBack() {
        Boolean thrown = false;
        try {
            insert new List<CoverageRule__c>{
                new CoverageRule__c(Name = 'One', Amount__c = 10),
                new CoverageRule__c(Name = 'Two', Amount__c = -1)
            };
        } catch (DmlException error) {
            thrown = true;
            Assert.areEqual(1, error.getDmlIndex(0), 'failing row');
        }
        Assert.isTrue(thrown, 'batch rejected');
        Assert.areEqual(0, [SELECT Id FROM CoverageRule__c].size(), 'batch rolled back');
    }

    @IsTest
    static void upsertIsValidated() {
        CoverageRuleLog.afterCount = 0;
        CoverageRule__c record = new CoverageRule__c(Name = 'Up', Amount__c = 10, ExternalId__c = 'X1');
        upsert record ExternalId__c;
        Boolean thrown = false;
        try {
            CoverageRule__c again = new CoverageRule__c(Amount__c = 5, ExternalId__c = 'X1');
            upsert again ExternalId__c;
        } catch (DmlException error) {
            thrown = true;
            Assert.areEqual('Amount cannot decrease', error.getDmlMessage(0), 'upsert update path');
        }
        Assert.isTrue(thrown, 'upsert rejected');

        List<Database.UpsertResult> results = Database.upsert(new List<CoverageRule__c>{
            new CoverageRule__c(Name = 'New', Stage__c = 'Closed'),
            new CoverageRule__c(Id = record.Id, Amount__c = 20),
            new CoverageRule__c(Name = 'Ok', Amount__c = 1)
        }, false);
        Assert.isFalse(results[0].isSuccess(), 'upsert insert rejected');
        Assert.areEqual('New records cannot be closed', results[0].getErrors()[0].getMessage(), 'upsert isnew');
        Assert.isTrue(results[1].isSuccess(), 'upsert update accepted');
        Assert.isTrue(results[2].isCreated(), 'upsert insert accepted');
        Assert.areEqual(3, CoverageRuleLog.afterCount, 'after triggers skip rejected upsert');
    }

    @IsTest
    static void rulesApplyWithoutTriggers() {
        List<CoverageRulePlain__c> rows = new List<CoverageRulePlain__c>{
            new CoverageRulePlain__c(Name = 'Bad', Amount__c = -1),
            new CoverageRulePlain__c(Name = 'Good', Amount__c = 10)
        };
        List<Database.SaveResult> inserted = Database.insert(rows, false);
        assertRejected(inserted[0], 'Plain amount rejected');
        Assert.isTrue(inserted[1].isSuccess(), 'plain insert');
        assertRejected(Database.update(new CoverageRulePlain__c(Id = rows[1].Id, Amount__c = 500), false), 'Plain amount rejected');
        List<Database.UpsertResult> upserted = Database.upsert(new List<CoverageRulePlain__c>{
            new CoverageRulePlain__c(Id = rows[1].Id, Amount__c = 500),
            new CoverageRulePlain__c(Name = 'Fresh', Amount__c = 500)
        }, false);
        Assert.isFalse(upserted[0].isSuccess(), 'plain upsert update rejected');
        Assert.isTrue(upserted[1].isSuccess(), 'plain upsert insert accepted');
    }
}
