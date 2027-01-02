@IsTest
private class CoverageWide4CTest {
    @IsTest static void selectOptionsSortByLabel() {
        List<SelectOption> options = new List<SelectOption>{
            new SelectOption('1', 'Zeta'), new SelectOption('3', 'Alpha'), new SelectOption('2', 'Mid')
        };
        options.sort();
        System.assertEquals('Alpha', options[0].getLabel());
        System.assertEquals('Mid', options[1].getLabel());
        System.assertEquals('Zeta', options[2].getLabel());
    }

    @IsTest static void isPickvalMatchesBlank() {
        System.assert(Database.insert(new Wide4CItem__c(Name = 'blank'), false).isSuccess());
        System.assert(!Database.insert(new Wide4CItem__c(Name = 'blank', Choice__c = 'One'), false).isSuccess());
        System.assert(!Database.insert(new Wide4CItem__c(Name = 'needs'), false).isSuccess());
        System.assert(Database.insert(new Wide4CItem__c(Name = 'needs', Choice__c = 'Two'), false).isSuccess());
    }

    @IsTest static void standardTaskDefaults() {
        System.assertEquals('Not Started', (String) Task.Status.getDescribe().getDefaultValue());
        Task t = (Task) Task.SObjectType.newSObject(null, true);
        System.assertEquals('Not Started', t.Status);
        System.assertEquals('Normal', t.Priority);
    }

    @IsTest static void activityLookupChildren() {
        Wide4CItem__c item = new Wide4CItem__c(Name = 'parent');
        insert item;
        insert new Task(Subject = 'child', Status = 'Completed', Wide4CItem__c = item.Id);
        Wide4CItem__c loaded = [SELECT Id, (SELECT Id, Subject, Status FROM Wide4CTasks__r) FROM Wide4CItem__c WHERE Id = :item.Id];
        System.assertEquals(1, loaded.Wide4CTasks__r.size());
        System.assertEquals('child', loaded.Wide4CTasks__r[0].Subject);
        System.assertEquals('Completed', loaded.Wide4CTasks__r[0].Status);
    }

    @IsTest static void triggerErrorDoesNotStick() {
        Wide4CItem__c item = new Wide4CItem__c(Name = 'ok');
        insert item;
        item.Name = 'reject';
        Boolean failed = false;
        try { update item; } catch (DmlException e) { failed = true; }
        System.assert(failed);
        item.Name = 'fixed';
        update item;
        System.assertEquals('fixed', [SELECT Name FROM Wide4CItem__c WHERE Id = :item.Id].Name);
    }

    @IsTest static void contractEndDateFollowsTerm() {
        Account a = new Account(Name = 'Acme');
        insert a;
        Contract c = new Contract(AccountId = a.Id, Status = 'Draft', StartDate = Date.newInstance(2026, 1, 1), ContractTerm = 12);
        insert c;
        System.assertEquals(Date.newInstance(2026, 12, 31), [SELECT EndDate FROM Contract WHERE Id = :c.Id].EndDate);
    }

    @IsTest static void syncedQuoteIsSyncing() {
        Opportunity o = new Opportunity(Name = 'Deal', StageName = 'Prospecting', CloseDate = Date.today());
        insert o;
        Quote q = new Quote(Name = 'Q', OpportunityId = o.Id);
        insert q;
        System.assertEquals(false, [SELECT IsSyncing FROM Quote WHERE Id = :q.Id].IsSyncing);
        o.SyncedQuoteId = q.Id;
        update o;
        System.assertEquals(true, [SELECT IsSyncing FROM Quote WHERE Id = :q.Id].IsSyncing);
    }
}
