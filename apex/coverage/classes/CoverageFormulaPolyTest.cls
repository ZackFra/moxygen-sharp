@IsTest
private class CoverageFormulaPolyTest {
    @IsTest
    static void taskWhatNameFollowsAccountContactAndOpportunity() {
        Account account = new Account(Name = 'Poly Account Triggered');
        insert account;
        Contact contact = new Contact(LastName = 'PolyContact', FirstName = 'What', Name = 'What PolyContact');
        insert contact;
        Opportunity opportunity = new Opportunity(Name = 'Poly Opportunity', StageName = 'Prospecting', CloseDate = Date.newInstance(2026, 6, 1));
        insert opportunity;

        Task accountTask = new Task(Subject = 'Account What', Status = 'Not Started', WhatId = account.Id);
        insert accountTask;
        Task contactTask = new Task(Subject = 'Contact What', Status = 'Not Started', WhatId = contact.Id);
        insert contactTask;
        Task opportunityTask = new Task(Subject = 'Opportunity What', Status = 'Not Started', WhatId = opportunity.Id);
        insert opportunityTask;

        Assert.areEqual('Poly Account Triggered', accountTask.get('WhatName__c'), 'in-memory account what name');

        Task foundAccount = [SELECT WhatName__c, LowerWhatName__c FROM Task WHERE Id = :accountTask.Id];
        Task foundContact = [SELECT WhatName__c FROM Task WHERE Id = :contactTask.Id];
        Task foundOpportunity = [SELECT WhatName__c FROM Task WHERE Id = :opportunityTask.Id];
        Assert.areEqual('Poly Account Triggered', foundAccount.get('WhatName__c'), 'account what name');
        Assert.areEqual('Poly Account Triggered', foundAccount.get('LowerWhatName__c'), 'lowercase what relationship');
        Assert.areEqual('What PolyContact', foundContact.get('WhatName__c'), 'contact what name');
        Assert.areEqual('Poly Opportunity', foundOpportunity.get('WhatName__c'), 'opportunity what name');
        Assert.areEqual('Poly Account Triggered', foundAccount.get('WhatName__c'), 'dynamic polymorphic what read');

        account.Name = 'Poly Account Updated';
        update account;
        Task updated = [SELECT WhatName__c FROM Task WHERE Id = :accountTask.Id];
        Assert.areEqual('Poly Account Updated', updated.get('WhatName__c'), 'formula follows related account name');
    }

    @IsTest
    static void taskWhoEmailFollowsContactAndLead() {
        Contact contact = new Contact(LastName = 'WhoContact', Name = 'WhoContact', Email = 'who.contact@example.com');
        insert contact;
        Lead lead = new Lead(LastName = 'WhoLead', Name = 'WhoLead', Company = 'Poly Co', Email = 'who.lead@example.com');
        insert lead;

        Task contactTask = new Task(Subject = 'Contact Who', Status = 'Not Started', WhoId = contact.Id);
        insert contactTask;
        Task leadTask = new Task(Subject = 'Lead Who', Status = 'Not Started', WhoId = lead.Id);
        insert leadTask;

        Task foundContact = [SELECT WhoName__c, WhoEmail__c, LowerWhoEmail__c FROM Task WHERE Id = :contactTask.Id];
        Task foundLead = [SELECT WhoName__c, WhoEmail__c FROM Task WHERE Id = :leadTask.Id];
        Assert.areEqual('WhoContact', foundContact.get('WhoName__c'), 'contact who name');
        Assert.areEqual('who.contact@example.com', foundContact.get('WhoEmail__c'), 'contact who email');
        Assert.areEqual('who.contact@example.com', foundContact.get('LowerWhoEmail__c'), 'lowercase who email');
        Assert.areEqual('WhoLead', foundLead.get('WhoName__c'), 'lead who name');
        Assert.areEqual('who.lead@example.com', foundLead.get('WhoEmail__c'), 'lead who email');
    }

    @IsTest
    static void blankPolymorphicLookupsStayBlank() {
        Task orphan = new Task(Subject = 'No Related', Status = 'Not Started');
        insert orphan;

        Task found = [SELECT WhatName__c, WhoName__c, WhoEmail__c, LowerWhatName__c FROM Task WHERE Id = :orphan.Id];
        Assert.areEqual(null, found.get('WhatName__c'), 'blank what leaves name blank');
        Assert.areEqual(null, found.get('WhoName__c'), 'blank who leaves name blank');
        Assert.areEqual(null, found.get('WhoEmail__c'), 'blank who leaves email blank');
        Assert.areEqual(null, found.get('LowerWhatName__c'), 'blank what stays blank after case normalization');
    }

    @IsTest
    static void eventWhatAndWhoFormulasEvaluate() {
        Account account = new Account(Name = 'Event Account Triggered');
        insert account;
        Contact contact = new Contact(LastName = 'EventContact', Name = 'EventContact', Email = 'event.who@example.com');
        insert contact;

        Event meeting = new Event(Subject = 'Poly Event', WhatId = account.Id, WhoId = contact.Id);
        insert meeting;

        Event found = [SELECT WhatName__c, WhoEmail__c FROM Event WHERE Id = :meeting.Id];
        Assert.areEqual('Event Account Triggered', found.get('WhatName__c'), 'event what name');
        Assert.areEqual('event.who@example.com', found.get('WhoEmail__c'), 'event who email');
    }
}
