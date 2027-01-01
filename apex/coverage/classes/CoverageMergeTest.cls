@IsTest
private class CoverageMergeTest {
    @IsTest
    static void accountMergeReparentsChildrenAndCopiesBlankFields() {
        Account master = new Account(Name = 'Merge Master');
        Account duplicate = new Account(Name = 'Merge Duplicate', Phone = '555-0199');
        insert master;
        insert duplicate;

        Contact contact = new Contact(LastName = 'Merged', AccountId = duplicate.Id);
        insert contact;
        Opportunity opportunity = new Opportunity(
            Name = 'Merged Deal',
            AccountId = duplicate.Id,
            StageName = 'Prospecting',
            CloseDate = Date.today()
        );
        insert opportunity;
        Case relatedCase = new Case(Subject = 'Merged Case', AccountId = duplicate.Id, Status = 'New');
        insert relatedCase;

        Database.MergeResult result = Database.merge(master, duplicate.Id);

        Assert.isTrue(result.isSuccess(), 'account merge succeeded');
        Assert.areEqual(master.Id, result.getId(), 'master id');
        Assert.areEqual(0, [SELECT Id FROM Account WHERE Id = :duplicate.Id].size(), 'duplicate deleted');

        Contact movedContact = [SELECT AccountId FROM Contact WHERE Id = :contact.Id];
        Assert.areEqual(master.Id, movedContact.AccountId, 'contact reparented');
        Opportunity movedOpportunity = [SELECT AccountId FROM Opportunity WHERE Id = :opportunity.Id];
        Assert.areEqual(master.Id, movedOpportunity.AccountId, 'opportunity reparented');
        Case movedCase = [SELECT AccountId FROM Case WHERE Id = :relatedCase.Id];
        Assert.areEqual(master.Id, movedCase.AccountId, 'case reparented');

        Set<Id> relatedIds = new Set<Id>(result.getUpdatedRelatedIds());
        Assert.isTrue(relatedIds.contains(contact.Id), 'related contact id');
        Assert.isTrue(relatedIds.contains(opportunity.Id), 'related opportunity id');
        Assert.isTrue(relatedIds.contains(relatedCase.Id), 'related case id');

        Set<Id> mergedIds = new Set<Id>(result.getMergedRecordIds());
        Assert.isTrue(mergedIds.contains(duplicate.Id), 'merged duplicate id');

        Account storedMaster = [SELECT Phone FROM Account WHERE Id = :master.Id];
        Assert.areEqual('555-0199', storedMaster.Phone, 'blank master phone copied');
    }

    @IsTest
    static void contactMergeReparentsCasesAndCopiesBlankFields() {
        Account account = new Account(Name = 'Contact Merge');
        insert account;
        Contact master = new Contact(LastName = 'Master', AccountId = account.Id);
        Contact duplicate = new Contact(LastName = 'Duplicate', Email = 'dup@example.com', AccountId = account.Id);
        insert master;
        insert duplicate;

        Case relatedCase = new Case(Subject = 'Contact Case', ContactId = duplicate.Id, AccountId = account.Id, Status = 'New');
        insert relatedCase;
        Task relatedTask = new Task(Subject = 'Contact Task', WhoId = duplicate.Id, Status = 'Not Started');
        insert relatedTask;

        Database.MergeResult result = Database.merge(master, duplicate);
        Assert.isTrue(result.isSuccess(), 'contact merge succeeded');
        Assert.areEqual(master.Id, result.getId(), 'master contact id');
        Assert.areEqual(0, [SELECT Id FROM Contact WHERE Id = :duplicate.Id].size(), 'duplicate contact deleted');

        Case movedCase = [SELECT ContactId FROM Case WHERE Id = :relatedCase.Id];
        Assert.areEqual(master.Id, movedCase.ContactId, 'case contact reparented');
        Task movedTask = [SELECT WhoId FROM Task WHERE Id = :relatedTask.Id];
        Assert.areEqual(master.Id, movedTask.WhoId, 'task who reparented');

        Set<Id> relatedIds = new Set<Id>(result.getUpdatedRelatedIds());
        Assert.isTrue(relatedIds.contains(relatedCase.Id), 'related case id');
        Assert.isTrue(relatedIds.contains(relatedTask.Id), 'related task id');

        Contact storedMaster = [SELECT Email FROM Contact WHERE Id = :master.Id];
        Assert.areEqual('dup@example.com', storedMaster.Email, 'blank master email copied');
    }

    @IsTest
    static void mergeRejectsSameIdAndMismatchedTypes() {
        Account master = new Account(Name = 'Same Id');
        insert master;
        Contact other = new Contact(LastName = 'Other');
        insert other;

        Boolean sameIdFailed = false;
        try {
            Database.merge(master, master.Id);
        } catch (DmlException error) {
            sameIdFailed = true;
        }
        Assert.isTrue(sameIdFailed, 'same id rejected');
        Assert.areEqual(1, [SELECT Id FROM Account WHERE Id = :master.Id].size(), 'master kept after same-id merge');

        Boolean typeFailed = false;
        try {
            Database.merge(master, other);
        } catch (DmlException error) {
            typeFailed = true;
        }
        Assert.isTrue(typeFailed, 'mismatched types rejected');
        Assert.areEqual(1, [SELECT Id FROM Account WHERE Id = :master.Id].size(), 'account kept after type mismatch');
        Assert.areEqual(1, [SELECT Id FROM Contact WHERE Id = :other.Id].size(), 'contact kept after type mismatch');
    }
}
