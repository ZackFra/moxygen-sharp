@IsTest
private class CoverageActivityAccountTest {
    @IsTest
    static void taskWhatAccountPopulatesAccountIdAndFormula() {
        Account account = new Account(Name = 'Activity Account', BillingCity = 'Oakland');
        insert account;

        Task task = new Task(Subject = 'Account What', Status = 'Not Started', WhatId = account.Id);
        insert task;

        Task found = [SELECT AccountId, Account.Name, Account.BillingCity, AccountName__c, AccountBillingCity__c FROM Task WHERE Id = :task.Id];
        Assert.areEqual(account.Id, found.AccountId, 'account what supplies account id');
        Assert.areEqual('Activity Account Triggered', found.Account.Name, 'account relationship name');
        Assert.areEqual('Oakland', found.Account.get('BillingCity'), 'account relationship billing city');
        Assert.areEqual('Activity Account Triggered', found.get('AccountName__c'), 'account formula name');
        Assert.areEqual('Oakland', found.get('AccountBillingCity__c'), 'account formula billing city');
        Assert.areEqual(account.Id, task.AccountId, 'in-memory account id after insert');
        Formula.recalculateFormulas(new List<SObject>{ task });
        Assert.areEqual('Activity Account Triggered', task.get('AccountName__c'), 'in-memory account formula');
    }

    @IsTest
    static void taskWhatOpportunityUsesOpportunityAccount() {
        Account account = new Account(Name = 'Opportunity Account', BillingCity = 'Berkeley');
        insert account;
        Opportunity opportunity = new Opportunity(
            Name = 'Activity Opportunity',
            StageName = 'Prospecting',
            CloseDate = Date.newInstance(2026, 6, 1),
            AccountId = account.Id
        );
        insert opportunity;

        Task task = new Task(Subject = 'Opportunity What', Status = 'Not Started', WhatId = opportunity.Id);
        insert task;

        Task found = [SELECT AccountId, Account.Name, AccountName__c, AccountBillingCity__c FROM Task WHERE Id = :task.Id];
        Assert.areEqual(account.Id, found.AccountId, 'opportunity what supplies related account id');
        Assert.areEqual('Opportunity Account Triggered', found.Account.Name, 'opportunity account relationship name');
        Assert.areEqual('Opportunity Account Triggered', found.get('AccountName__c'), 'opportunity account formula name');
        Assert.areEqual('Berkeley', found.get('AccountBillingCity__c'), 'opportunity account formula billing city');
    }

    @IsTest
    static void taskWhatCaseUsesContactWhoAccount() {
        Account caseAccount = new Account(Name = 'Case Account');
        insert caseAccount;
        Account contactAccount = new Account(Name = 'Contact Account', BillingCity = 'San Jose');
        insert contactAccount;
        Contact contact = new Contact(LastName = 'ActivityContact', AccountId = contactAccount.Id);
        insert contact;
        Case caseRecord = new Case(Subject = 'Activity Case', Status = 'New', AccountId = caseAccount.Id, ContactId = contact.Id);
        insert caseRecord;

        Task task = new Task(
            Subject = 'Case What Contact Who',
            Status = 'Not Started',
            WhatId = caseRecord.Id,
            WhoId = contact.Id
        );
        insert task;

        Task found = [SELECT AccountId, Account.Name, AccountName__c FROM Task WHERE Id = :task.Id];
        Assert.areEqual(contactAccount.Id, found.AccountId, 'case what does not supply account id');
        Assert.areEqual('Contact Account Triggered', found.Account.Name, 'contact who account relationship');
        Assert.areEqual('Contact Account Triggered', found.get('AccountName__c'), 'contact who account formula');
    }

    @IsTest
    static void taskLeadWhoLeavesAccountBlank() {
        Lead lead = new Lead(LastName = 'ActivityLead', Company = 'Lead Co');
        insert lead;

        Task task = new Task(Subject = 'Lead Who', Status = 'Not Started', WhoId = lead.Id);
        insert task;

        Task found = [SELECT AccountId, Account.Name, AccountName__c FROM Task WHERE Id = :task.Id];
        Assert.areEqual(null, found.AccountId, 'lead who does not supply account id');
        Assert.areEqual(null, found.Account, 'lead who leaves account relationship blank');
        Assert.areEqual(null, found.get('AccountName__c'), 'lead who leaves account formula blank');
    }

    @IsTest
    static void blankWhatAndWhoLeaveAccountBlank() {
        Task task = new Task(Subject = 'No Related', Status = 'Not Started');
        insert task;

        Task found = [SELECT AccountId, Account.Name, AccountName__c, AccountBillingCity__c FROM Task WHERE Id = :task.Id];
        Assert.areEqual(null, found.AccountId, 'blank what and who leave account id blank');
        Assert.areEqual(null, found.Account, 'blank what and who leave account relationship blank');
        Assert.areEqual(null, found.get('AccountName__c'), 'blank activity leaves account formula blank');
        Assert.areEqual(null, found.get('AccountBillingCity__c'), 'blank activity leaves billing city formula blank');
    }

    @IsTest
    static void whatAccountTakesPrecedenceOverContactWho() {
        Account whatAccount = new Account(Name = 'What Account');
        insert whatAccount;
        Account whoAccount = new Account(Name = 'Who Account');
        insert whoAccount;
        Contact contact = new Contact(LastName = 'PrecedenceContact', AccountId = whoAccount.Id);
        insert contact;

        Task task = new Task(
            Subject = 'What Precedence',
            Status = 'Not Started',
            WhatId = whatAccount.Id,
            WhoId = contact.Id
        );
        insert task;

        Task found = [SELECT AccountId, AccountName__c FROM Task WHERE Id = :task.Id];
        Assert.areEqual(whatAccount.Id, found.AccountId, 'what account wins over contact who');
        Assert.areEqual('What Account Triggered', found.get('AccountName__c'), 'what account formula wins over who');
    }

    @IsTest
    static void suppliedAccountIdIsIgnoredAndDescribeIsReadOnly() {
        Account account = new Account(Name = 'Ignored Account');
        insert account;
        Account other = new Account(Name = 'Other Account');
        insert other;

        Schema.DescribeFieldResult describe = Task.SObjectType.getDescribe().fields.getMap().get('AccountId').getDescribe();
        Assert.isFalse(describe.isCreateable(), 'task account id is not createable');
        Assert.isFalse(describe.isUpdateable(), 'task account id is not updateable');
        Assert.isTrue(describe.isNillable(), 'task account id is nillable');
        Assert.isTrue(describe.isFilterable(), 'task account id is filterable');
        Assert.isTrue(describe.isGroupable(), 'task account id is groupable');
        Assert.isTrue(describe.isSortable(), 'task account id is sortable');
        Assert.areEqual('Account', describe.getRelationshipName(), 'task account relationship name');

        Task task = new Task(
            Subject = 'Ignored Account Id',
            Status = 'Not Started',
            WhatId = account.Id,
            AccountId = other.Id
        );
        insert task;

        Task inserted = [SELECT AccountId FROM Task WHERE Id = :task.Id];
        Assert.areEqual(account.Id, inserted.AccountId, 'client account id is ignored on insert');

        task.AccountId = other.Id;
        task.Subject = 'Ignored Account Id Updated';
        update task;

        Task updated = [SELECT AccountId, Subject FROM Task WHERE Id = :task.Id];
        Assert.areEqual(account.Id, updated.AccountId, 'client account id is ignored on update');
        Assert.areEqual('Ignored Account Id Updated', updated.Subject, 'update still writes createable fields');
    }

    @IsTest
    static void eventWhatOpportunityAndContactWhoEvaluateAccount() {
        Account account = new Account(Name = 'Event Opportunity Account', BillingCity = 'Oakland');
        insert account;
        Opportunity opportunity = new Opportunity(
            Name = 'Event Opportunity',
            StageName = 'Prospecting',
            CloseDate = Date.newInstance(2026, 7, 1),
            AccountId = account.Id
        );
        insert opportunity;
        Contact contact = new Contact(LastName = 'EventWho', AccountId = account.Id);
        insert contact;

        Event meeting = new Event(ActivityDateTime = Datetime.now(), DurationInMinutes = 30, Subject = 'Opportunity Event', WhatId = opportunity.Id, WhoId = contact.Id);
        insert meeting;

        Event found = [SELECT AccountId, Account.Name, AccountName__c, AccountBillingCity__c, WhatName__c FROM Event WHERE Id = :meeting.Id];
        Assert.areEqual(account.Id, found.AccountId, 'event opportunity what supplies account id');
        Assert.areEqual('Event Opportunity Account Triggered', found.Account.Name, 'event account relationship name');
        Assert.areEqual('Event Opportunity Account Triggered', found.get('AccountName__c'), 'event account formula name');
        Assert.areEqual('Oakland', found.get('AccountBillingCity__c'), 'event account formula billing city');
        Assert.areEqual('Event Opportunity', found.get('WhatName__c'), 'event polymorphic what formula still evaluates');

        Schema.DescribeFieldResult describe = Event.SObjectType.getDescribe().fields.getMap().get('AccountId').getDescribe();
        Assert.isFalse(describe.isCreateable(), 'event account id is not createable');
        Assert.isFalse(describe.isUpdateable(), 'event account id is not updateable');
        Assert.areEqual('Account', describe.getRelationshipName(), 'event account relationship name');
    }

    @IsTest
    static void customWhatAndContractWhatSupplyAccountId() {
        Account account = new Account(Name = 'Custom Account');
        insert account;
        Invoice__c invoice = new Invoice__c(Name = 'Activity Invoice', Account__c = account.Id);
        insert invoice;
        ActivityAccountChild__c child = new ActivityAccountChild__c(Name = 'Activity Child', Account__c = account.Id);
        insert child;
        Contract contract = new Contract(AccountId = account.Id, Status = 'Draft', StartDate = Date.today(), ContractTerm = 12);
        insert contract;

        Task invoiceTask = new Task(Subject = 'Invoice What', Status = 'Not Started', WhatId = invoice.Id);
        insert invoiceTask;
        Task childTask = new Task(Subject = 'Child What', Status = 'Not Started', WhatId = child.Id);
        insert childTask;
        Task contractTask = new Task(Subject = 'Contract What', Status = 'Not Started', WhatId = contract.Id);
        insert contractTask;

        Task foundInvoice = [SELECT AccountId, AccountName__c FROM Task WHERE Id = :invoiceTask.Id];
        Task foundChild = [SELECT AccountId, AccountName__c FROM Task WHERE Id = :childTask.Id];
        Task foundContract = [SELECT AccountId, Account.Name FROM Task WHERE Id = :contractTask.Id];
        Assert.areEqual(null, foundInvoice.AccountId, 'custom account lookup does not supply account id');
        Assert.areEqual(null, foundInvoice.get('AccountName__c'), 'custom lookup what leaves account formula blank');
        Assert.areEqual(account.Id, foundChild.AccountId, 'custom master-detail account child supplies account id');
        Assert.areEqual('Custom Account Triggered', foundChild.get('AccountName__c'), 'custom master-detail what account formula');
        Assert.areEqual(account.Id, foundContract.AccountId, 'contract what supplies account id');
        Assert.areEqual('Custom Account Triggered', foundContract.Account.Name, 'contract account relationship name');
    }
}
