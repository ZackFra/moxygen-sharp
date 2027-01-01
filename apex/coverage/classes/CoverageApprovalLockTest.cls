@IsTest
private class CoverageApprovalLockTest {
    @IsTest
    static void insertedRecordLocksAndUnlocks() {
        Account account = new Account(Name = 'Lock Cycle');
        insert account;
        Assert.isFalse(Approval.isLocked(account.Id), 'new record unlocked');
        Assert.isFalse(Approval.isLocked(account), 'new sobject unlocked');

        Approval.LockResult locked = Approval.lock(account.Id);
        Assert.isTrue(locked.isSuccess(), 'lock by id');
        Assert.areEqual(account.Id, locked.getId(), 'lock result id');
        Assert.areEqual(0, locked.getErrors().size(), 'lock errors empty');
        Assert.isTrue(Approval.isLocked(account.Id), 'locked after lock');

        Approval.UnlockResult unlocked = Approval.unlock(account);
        Assert.isTrue(unlocked.isSuccess(), 'unlock by sobject');
        Assert.areEqual(account.Id, unlocked.getId(), 'unlock result id');
        Assert.areEqual(0, unlocked.getErrors().size(), 'unlock errors empty');
        Assert.isFalse(Approval.isLocked(account), 'unlocked after unlock');
    }

    @IsTest
    static void isLockedListOverloadsReportStatus() {
        Account first = new Account(Name = 'Lock Map One');
        Account second = new Account(Name = 'Lock Map Two');
        insert first;
        insert second;
        Approval.lock(first);

        Map<Id, Boolean> byId = Approval.isLocked(new List<Id>{ first.Id, second.Id });
        Assert.areEqual(true, byId.get(first.Id), 'first id locked');
        Assert.areEqual(false, byId.get(second.Id), 'second id unlocked');

        Map<Id, Boolean> byRecord = Approval.isLocked(new List<SObject>{ first, second });
        Assert.areEqual(true, byRecord.get(first.Id), 'first record locked');
        Assert.areEqual(false, byRecord.get(second.Id), 'second record unlocked');
    }

    @IsTest
    static void lockAndUnlockCoverRemainingOverloads() {
        Account byRecord = new Account(Name = 'Lock Record');
        Account byIdList = new Account(Name = 'Lock Id List');
        Account byRecordList = new Account(Name = 'Lock Record List');
        insert byRecord;
        insert byIdList;
        insert byRecordList;

        Assert.isTrue(Approval.lock(byRecord).isSuccess(), 'lock sobject');
        Assert.isTrue(Approval.isLocked(byRecord.Id), 'sobject lock stored');
        Assert.isTrue(Approval.unlock(byRecord.Id).isSuccess(), 'unlock id');
        Assert.isFalse(Approval.isLocked(byRecord.Id), 'sobject unlocked');

        List<Approval.LockResult> idLocks = Approval.lock(new List<Id>{ byIdList.Id });
        Assert.areEqual(1, idLocks.size(), 'id list lock size');
        Assert.isTrue(idLocks[0].isSuccess(), 'id list lock');
        List<Approval.UnlockResult> idUnlocks = Approval.unlock(new List<Id>{ byIdList.Id }, true);
        Assert.isTrue(idUnlocks[0].isSuccess(), 'id list unlock');

        List<Approval.LockResult> recordLocks = Approval.lock(new List<SObject>{ byRecordList }, true);
        Assert.isTrue(recordLocks[0].isSuccess(), 'record list lock');
        List<Approval.UnlockResult> recordUnlocks = Approval.unlock(new List<SObject>{ byRecordList });
        Assert.isTrue(recordUnlocks[0].isSuccess(), 'record list unlock');
        Assert.isFalse(Approval.isLocked(byRecordList.Id), 'record list unlocked');
    }

    @IsTest
    static void missingRecordFailsAndPartialSuccessKeepsLocks() {
        Account present = new Account(Name = 'Lock Present');
        Account gone = new Account(Name = 'Lock Gone');
        insert present;
        insert gone;
        Id missingId = gone.Id;
        delete gone;

        Approval.LockResult partial = Approval.lock(missingId, false);
        Assert.isFalse(partial.isSuccess(), 'missing lock fails');
        Assert.areEqual(null, partial.getId(), 'failed lock id empty');
        Assert.isTrue(partial.getErrors().size() > 0, 'missing lock error');
        Assert.isFalse(Approval.isLocked(present.Id), 'present still unlocked');

        Boolean thrown = false;
        try {
            Approval.lock(missingId);
        } catch (DmlException error) {
            thrown = true;
        }
        Assert.isTrue(thrown, 'all or nothing lock throws');

        List<Approval.LockResult> mixed = Approval.lock(new List<Id>{ present.Id, missingId }, false);
        Assert.areEqual(2, mixed.size(), 'partial results');
        Assert.isTrue(mixed[0].isSuccess(), 'present locked');
        Assert.isFalse(mixed[1].isSuccess(), 'missing failed');
        Assert.isTrue(Approval.isLocked(present.Id), 'partial lock kept');

        Approval.unlock(present.Id);
        thrown = false;
        try {
            Approval.lock(new List<Id>{ present.Id, missingId }, true);
        } catch (DmlException error) {
            thrown = true;
        }
        Assert.isTrue(thrown, 'all or nothing list throws');
        Assert.isFalse(Approval.isLocked(present.Id), 'failed batch rolled back');

        Approval.UnlockResult missingUnlock = Approval.unlock(missingId, false);
        Assert.isFalse(missingUnlock.isSuccess(), 'missing unlock fails');
        Assert.isTrue(missingUnlock.getErrors().size() > 0, 'missing unlock error');
    }

    @IsTest
    static void lockAndUnlockCountAsDml() {
        Account account = new Account(Name = 'Lock Limits');
        insert account;
        Test.startTest();
        Integer statements = Limits.getDmlStatements();
        Integer rows = Limits.getDmlRows();
        Approval.lock(account.Id);
        Assert.areEqual(statements + 1, Limits.getDmlStatements(), 'lock statement');
        Assert.areEqual(rows + 1, Limits.getDmlRows(), 'lock row');
        Approval.unlock(new List<Id>{ account.Id });
        Assert.areEqual(statements + 2, Limits.getDmlStatements(), 'unlock statement');
        Assert.areEqual(rows + 2, Limits.getDmlRows(), 'unlock row');
        Test.stopTest();
    }

    @IsTest
    static void savepointRestoresLockState() {
        Account account = new Account(Name = 'Lock Savepoint');
        insert account;
        Approval.lock(account.Id);
        Savepoint lockedPoint = Database.setSavepoint();
        Approval.unlock(account.Id);
        Assert.isFalse(Approval.isLocked(account.Id), 'unlocked before rollback');
        Database.rollback(lockedPoint);
        Assert.isTrue(Approval.isLocked(account.Id), 'rollback restored lock');

        Savepoint unlockedPoint = Database.setSavepoint();
        Approval.unlock(account.Id);
        Database.rollback(unlockedPoint);
        Assert.isTrue(Approval.isLocked(account.Id), 'rollback restored after unlock');

        Approval.unlock(account.Id);
        Savepoint openPoint = Database.setSavepoint();
        Approval.lock(account.Id);
        Database.rollback(openPoint);
        Assert.isFalse(Approval.isLocked(account.Id), 'rollback cleared later lock');
    }

    @IsTest
    static void adminCanEditAndDeleteLockedRecord() {
        Account account = new Account(Name = 'Lock Admin');
        insert account;
        Approval.lock(account.Id);
        Assert.isTrue(Approval.isLocked(account.Id), 'admin lock stored');

        account.Phone = '555-0100';
        update account;
        Account stored = [SELECT Phone FROM Account WHERE Id = :account.Id];
        Assert.areEqual('555-0100', stored.Phone, 'admin updated locked record');
        Assert.isTrue(Approval.isLocked(account.Id), 'still locked after update');

        delete account;
        Assert.areEqual(0, [SELECT Id FROM Account WHERE Id = :account.Id].size(), 'admin deleted locked record');
    }
}
