@IsTest
private class CoverageStandardRollupsTest {
    @IsTest static void savedTextIsNormalized() {
        Account a = new Account(Name = 'a', Site = ' spaced ', Industry = 'Energy');
        insert a;
        Contact c = new Contact(LastName = 'Lee', Email = 'Ann@Example.com', Phone = '123');
        insert c;
        Assert.areEqual('spaced', [SELECT Site FROM Account].Site);
        Assert.areEqual('ann@example.com', [SELECT Email FROM Contact].Email);
        Assert.areEqual('Energy', [SELECT toLabel(Industry) FROM Account].Industry);
        Database.Error e = Database.insert(new Account(Id = a.Id, Name = 'x'), false).getErrors()[0];
        Assert.areEqual('INVALID_FIELD_FOR_INSERT_UPDATE|cannot specify Id in an insert call', e.getStatusCode() + '|' + e.getMessage());
        Assert.areEqual('STRING_TOO_LONG', String.valueOf(Database.insert(new Contact(LastName = 'x'.repeat(81)), false).getErrors()[0].getStatusCode()));
        Case k = new Case(ContactId = c.Id);
        insert k;
        Assert.areEqual('ann@example.com', [SELECT ContactEmail FROM Case].ContactEmail);
    }

    @IsTest static void campaignMembers() {
        Contact c = new Contact(FirstName = 'Ann', LastName = 'Lee');
        insert c;
        Campaign k = new Campaign(Name = 'k');
        insert k;
        CampaignMember m = new CampaignMember(CampaignId = k.Id, ContactId = c.Id);
        insert m;
        m = [SELECT Status, HasResponded, Type, Name FROM CampaignMember];
        Assert.areEqual('Sent|false|Contact|Ann Lee', m.Status + '|' + m.HasResponded + '|' + m.Type + '|' + m.Name);
        update new CampaignMember(Id = m.Id, Status = 'Responded');
        k = [SELECT NumberOfContacts, NumberOfResponses FROM Campaign];
        Assert.areEqual('1|1', k.NumberOfContacts + '|' + k.NumberOfResponses);
        delete m;
        Assert.areEqual(0, [SELECT NumberOfContacts FROM Campaign].NumberOfContacts);
    }

    @IsTest static void lineItemsRollUp() {
        Product2 p = new Product2(Name = 'p', IsActive = true);
        insert p;
        PricebookEntry e = new PricebookEntry(Pricebook2Id = Test.getStandardPricebookId(), Product2Id = p.Id, UnitPrice = 50, IsActive = true);
        insert e;
        Opportunity o = new Opportunity(Name = 'o', StageName = 'Prospecting', CloseDate = Date.today(), Amount = 100);
        insert o;
        OpportunityLineItem li = new OpportunityLineItem(OpportunityId = o.Id, PricebookEntryId = e.Id, Quantity = 2, UnitPrice = 40);
        insert li;
        Assert.areEqual('o p', [SELECT Name FROM OpportunityLineItem].Name);
        o = [SELECT Amount, Pricebook2Id, TotalOpportunityQuantity, ExpectedRevenue FROM Opportunity];
        Assert.areEqual(80, o.Amount);
        Assert.areEqual(2, o.TotalOpportunityQuantity);
        Assert.areEqual(8, o.ExpectedRevenue);
        Assert.isNotNull(o.Pricebook2Id);
        delete li;
        o = [SELECT Amount, HasOpportunityLineItem FROM Opportunity];
        Assert.areEqual(0, o.Amount);
        Assert.isFalse(o.HasOpportunityLineItem);
    }

    @IsTest static void conversionCopiesFields() {
        Lead l = new Lead(FirstName = 'F', LastName = 'L', Company = 'Co', Email = 'f@co.com', Industry = 'Energy', City = 'X', LeadSource = 'Web');
        insert l;
        Database.LeadConvert lc = new Database.LeadConvert();
        lc.setLeadId(l.Id);
        lc.setConvertedStatus('Closed - Converted');
        Database.LeadConvertResult r = Database.convertLead(lc);
        Contact n = [SELECT FirstName, Email, MailingCity FROM Contact WHERE Id = :r.getContactId()];
        Assert.areEqual('F|f@co.com|X', n.FirstName + '|' + n.Email + '|' + n.MailingCity);
        Account a = [SELECT Industry, BillingCity FROM Account WHERE Id = :r.getAccountId()];
        Assert.areEqual('Energy|X', a.Industry + '|' + a.BillingCity);
        Assert.areEqual('Web', [SELECT LeadSource FROM Opportunity WHERE Id = :r.getOpportunityId()].LeadSource);
    }

    @IsTest static void eventsAssetsNotes() {
        Event e = new Event(Subject = 's', ActivityDate = Date.newInstance(2025, 1, 2), IsAllDayEvent = true);
        insert e;
        e = [SELECT StartDateTime, EndDateTime, DurationInMinutes, EndDate FROM Event];
        Assert.areEqual(Datetime.newInstanceGmt(2025, 1, 2), e.StartDateTime);
        Assert.areEqual(e.StartDateTime, e.EndDateTime);
        Assert.areEqual(1440, e.DurationInMinutes);
        Assert.areEqual(Date.newInstance(2025, 1, 2), e.EndDate);
        Account a = new Account(Name = 'a');
        insert a;
        Asset s = new Asset(Name = 's', AccountId = a.Id);
        insert s;
        Asset q = [SELECT IsCompetitorProduct, RootAssetId FROM Asset];
        Assert.isFalse(q.IsCompetitorProduct);
        Assert.areEqual(s.Id, q.RootAssetId);
        insert new Note(Title = 'n', ParentId = a.Id);
        Assert.isFalse([SELECT IsPrivate FROM Note].IsPrivate);
    }

    @IsTest static void standardDescribe() {
        Assert.areEqual('Account ID', Contact.AccountId.getDescribe().getLabel());
        Assert.areEqual('Employees', Account.NumberOfEmployees.getDescribe().getLabel());
        Assert.areEqual('Stage', Opportunity.StageName.getDescribe().getLabel());
        Assert.areEqual(2, Opportunity.Amount.getDescribe().getScale());
        Assert.areEqual(0, Account.AnnualRevenue.getDescribe().getScale());
        Assert.areEqual('Created Date', Quote.CreatedDate.getDescribe().getLabel());
    }
}
