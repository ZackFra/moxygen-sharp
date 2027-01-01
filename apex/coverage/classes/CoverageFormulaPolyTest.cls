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

        Task found = [SELECT WhatName__c, WhoName__c, WhoEmail__c, LowerWhatName__c, WhatAccountName__c, WhatBillingCity__c, WhoContactEmail__c, WhoCompany__c FROM Task WHERE Id = :orphan.Id];
        Assert.areEqual(null, found.get('WhatName__c'), 'blank what leaves name blank');
        Assert.areEqual(null, found.get('WhoName__c'), 'blank who leaves name blank');
        Assert.areEqual(null, found.get('WhoEmail__c'), 'blank who leaves email blank');
        Assert.areEqual(null, found.get('LowerWhatName__c'), 'blank what stays blank after case normalization');
        Assert.areEqual(null, found.get('WhatAccountName__c'), 'blank what leaves nested account name blank');
        Assert.areEqual(null, found.get('WhatBillingCity__c'), 'blank what leaves type-specific billing city blank');
        Assert.areEqual(null, found.get('WhoContactEmail__c'), 'blank who leaves contact email blank');
        Assert.areEqual(null, found.get('WhoCompany__c'), 'blank who leaves lead company blank');
    }

    @IsTest
    static void eventWhatAndWhoFormulasEvaluate() {
        Account account = new Account(Name = 'Event Account', BillingCity = 'Oakland');
        insert account;
        Contact contact = new Contact(LastName = 'EventContact', Name = 'EventContact', Email = 'event.who@example.com');
        insert contact;

        Event meeting = new Event(Subject = 'Poly Event', WhatId = account.Id, WhoId = contact.Id);
        insert meeting;

        Event found = [SELECT WhatName__c, WhoEmail__c, WhatAccountName__c, WhatBillingCity__c, WhoContactEmail__c FROM Event WHERE Id = :meeting.Id];
        Assert.areEqual('Event Account Triggered', found.get('WhatName__c'), 'event what name');
        Assert.areEqual('event.who@example.com', found.get('WhoEmail__c'), 'event who email');
        Assert.areEqual('Event Account Triggered', found.get('WhatAccountName__c'), 'event nested account name');
        Assert.areEqual('Oakland', found.get('WhatBillingCity__c'), 'event type-specific account billing city');
        Assert.areEqual('event.who@example.com', found.get('WhoContactEmail__c'), 'event nested contact email');
    }

    @IsTest
    static void nestedAccountPathFollowsWhatAccountAndOpportunity() {
        Account account = new Account(Name = 'Nested Account', BillingCity = 'Berkeley');
        insert account;
        Opportunity opportunity = new Opportunity(Name = 'Nested Opportunity', StageName = 'Prospecting', CloseDate = Date.newInstance(2026, 6, 1), AccountId = account.Id, Amount = 250);
        insert opportunity;
        Contact contact = new Contact(LastName = 'NestedContact', Name = 'NestedContact');
        insert contact;

        Task accountTask = new Task(Subject = 'Account Nested', Status = 'Not Started', WhatId = account.Id);
        insert accountTask;
        Task opportunityTask = new Task(Subject = 'Opportunity Nested', Status = 'Not Started', WhatId = opportunity.Id);
        insert opportunityTask;
        Task contactTask = new Task(Subject = 'Contact Nested', Status = 'Not Started', WhatId = contact.Id);
        insert contactTask;

        Task foundAccount = [SELECT WhatAccountName__c, LowerWhatAccountName__c, WhatAccountCity__c FROM Task WHERE Id = :accountTask.Id];
        Task foundOpportunity = [SELECT WhatAccountName__c, WhatOpportunityAmount__c, WhatAccountCity__c FROM Task WHERE Id = :opportunityTask.Id];
        Task foundContact = [SELECT WhatAccountName__c, WhatOpportunityAmount__c FROM Task WHERE Id = :contactTask.Id];
        Assert.areEqual('Nested Account Triggered', foundAccount.get('WhatAccountName__c'), 'account what nested name');
        Assert.areEqual('Nested Account Triggered', foundAccount.get('LowerWhatAccountName__c'), 'lowercase nested account path');
        Assert.areEqual('Berkeley', foundAccount.get('WhatAccountCity__c'), 'account what nested billing city');
        Assert.areEqual('Nested Account Triggered', foundOpportunity.get('WhatAccountName__c'), 'opportunity what follows related account name');
        Assert.areEqual('Berkeley', foundOpportunity.get('WhatAccountCity__c'), 'opportunity what follows related account city');
        Assert.areEqual(250, foundOpportunity.get('WhatOpportunityAmount__c'), 'opportunity type-qualified amount');
        Assert.areEqual(null, foundContact.get('WhatAccountName__c'), 'contact without account leaves nested name blank');
        Assert.areEqual(null, foundContact.get('WhatOpportunityAmount__c'), 'contact what leaves opportunity amount blank');
    }

    @IsTest
    static void typeSpecificPolymorphicFieldsFollowRelatedType() {
        Account account = new Account(Name = 'City Account', BillingCity = 'Oakland');
        insert account;
        Opportunity opportunity = new Opportunity(Name = 'Amount Opportunity', StageName = 'Prospecting', CloseDate = Date.newInstance(2026, 7, 1), Amount = 80);
        insert opportunity;
        Contact contact = new Contact(LastName = 'TypeContact', Name = 'TypeContact', Email = 'type.contact@example.com');
        insert contact;
        Lead lead = new Lead(LastName = 'TypeLead', Name = 'TypeLead', Company = 'Type Co', Email = 'type.lead@example.com');
        insert lead;

        Task accountTask = new Task(Subject = 'Account Type', Status = 'Not Started', WhatId = account.Id);
        insert accountTask;
        Task opportunityTask = new Task(Subject = 'Opportunity Type', Status = 'Not Started', WhatId = opportunity.Id);
        insert opportunityTask;
        Task contactTask = new Task(Subject = 'Contact Who Type', Status = 'Not Started', WhoId = contact.Id);
        insert contactTask;
        Task leadTask = new Task(Subject = 'Lead Who Type', Status = 'Not Started', WhoId = lead.Id);
        insert leadTask;

        Task foundAccount = [SELECT WhatBillingCity__c, WhatAccountCity__c FROM Task WHERE Id = :accountTask.Id];
        Task foundOpportunity = [SELECT WhatBillingCity__c, WhatOpportunityAmount__c, WhatAccountCity__c FROM Task WHERE Id = :opportunityTask.Id];
        Task foundContact = [SELECT WhoContactEmail__c, WhoCompany__c FROM Task WHERE Id = :contactTask.Id];
        Task foundLead = [SELECT WhoContactEmail__c, WhoCompany__c FROM Task WHERE Id = :leadTask.Id];
        Assert.areEqual('Oakland', foundAccount.get('WhatBillingCity__c'), 'account billing city evaluates');
        Assert.areEqual('Oakland', foundAccount.get('WhatAccountCity__c'), 'account nested billing city evaluates');
        Assert.areEqual(null, foundOpportunity.get('WhatBillingCity__c'), 'opportunity what leaves account billing city blank');
        Assert.areEqual(80, foundOpportunity.get('WhatOpportunityAmount__c'), 'opportunity amount evaluates');
        Assert.areEqual(null, foundOpportunity.get('WhatAccountCity__c'), 'opportunity without account leaves nested city blank');
        Assert.areEqual('type.contact@example.com', foundContact.get('WhoContactEmail__c'), 'contact nested email evaluates');
        Assert.areEqual(null, foundContact.get('WhoCompany__c'), 'contact who leaves lead company blank');
        Assert.areEqual(null, foundLead.get('WhoContactEmail__c'), 'lead who leaves contact email blank');
        Assert.areEqual('Type Co', foundLead.get('WhoCompany__c'), 'lead company evaluates');
    }
}
