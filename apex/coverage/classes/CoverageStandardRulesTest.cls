@IsTest
private class CoverageStandardRulesTest {
    static String code(Database.SaveResult r) { return String.valueOf(r.getErrors()[0].getStatusCode()); }

    @IsTest static void integrity() {
        Account a = new Account(Name = 'a');
        insert a;
        Assert.areEqual('NUMBER_OUTSIDE_VALID_RANGE', code(Database.insert(new Account(Name = 'x', NumberOfEmployees = 123456789), false)));
        Assert.areEqual('CIRCULAR_DEPENDENCY', code(Database.update(new Account(Id = a.Id, ParentId = a.Id), false)));
        Assert.areEqual('FIELD_INTEGRITY_EXCEPTION', code(Database.insert(new Opportunity(Name = 'x', StageName = 'Prospecting', CloseDate = Date.today(), Probability = 500), false)));
        Product2 p = new Product2(Name = 'p');
        insert p;
        insert new PricebookEntry(Pricebook2Id = Test.getStandardPricebookId(), Product2Id = p.Id, UnitPrice = 5);
        Assert.areEqual('p', [SELECT Name FROM PricebookEntry].Name);
        Assert.areEqual('DUPLICATE_VALUE', code(Database.insert(new PricebookEntry(Pricebook2Id = Test.getStandardPricebookId(), Product2Id = p.Id, UnitPrice = 5), false)));
        delete a;
        Assert.areEqual('ENTITY_IS_DELETED', code(Database.update(new Account(Id = a.Id, Name = 'x'), false)));
    }

    @IsTest static void primaryRole() {
        Contact c = new Contact(LastName = 'c'), d = new Contact(LastName = 'd');
        insert new List<Contact>{ c, d };
        Opportunity o = new Opportunity(Name = 'o', StageName = 'prospecting', CloseDate = Date.today());
        insert o;
        insert new OpportunityContactRole(OpportunityId = o.Id, ContactId = c.Id, IsPrimary = true);
        insert new OpportunityContactRole(OpportunityId = o.Id, ContactId = d.Id, IsPrimary = true);
        Assert.areEqual(1, [SELECT COUNT() FROM OpportunityContactRole WHERE IsPrimary = true]);
        o = [SELECT ContactId, StageName FROM Opportunity];
        Assert.areEqual(d.Id, o.ContactId);
        Assert.isTrue('Prospecting'.equals(o.StageName));
    }

    @IsTest static void conversionMovesActivity() {
        Lead l = new Lead(LastName = 'L', Company = 'Co');
        insert l;
        insert new Task(WhoId = l.Id, Subject = 's');
        Database.LeadConvert lc = new Database.LeadConvert();
        lc.setLeadId(l.Id);
        lc.setConvertedStatus([SELECT ApiName FROM LeadStatus WHERE IsConverted = false LIMIT 1].ApiName);
        Assert.isFalse(Database.convertLead(lc, false).isSuccess());
        lc.setConvertedStatus('Closed - Converted');
        Database.LeadConvertResult r = Database.convertLead(lc);
        Assert.areEqual(r.getContactId(), [SELECT WhoId FROM Task WHERE Subject = 's'].WhoId);
        Assert.areEqual(1, [SELECT COUNT() FROM OpportunityContactRole WHERE IsPrimary = true]);
    }

    @IsTest static void setupAndEmail() {
        insert new Group(Name = 'My Group X');
        Group g = [SELECT DeveloperName, Type FROM Group WHERE Name = 'My Group X'];
        Assert.areEqual('My_Group_X|Regular', g.DeveloperName + '|' + g.Type);
        Case k = new Case(Subject = 's');
        insert k;
        insert new EmailMessage(ParentId = k.Id, Subject = 'm');
        EmailMessage m = [SELECT Status, RelatedToId, ActivityId FROM EmailMessage];
        Assert.areEqual('3', m.Status);
        Assert.areEqual(k.Id, m.RelatedToId);
        Assert.isNotNull(m.ActivityId);
        insert new List<Product2>{ new Product2(Name = 'C'), new Product2(Name = 'b') };
        Assert.areEqual('b', [SELECT Name FROM Product2 ORDER BY Name][0].Name);
    }

    @IsTest static void lastActivity() {
        Account a = new Account(Name = 'a');
        insert a;
        Assert.isNull([SELECT LastActivityDate FROM Account].LastActivityDate);
        insert new Task(WhatId = a.Id, Subject = 's', Status = 'Completed', ActivityDate = Date.newInstance(2025, 3, 4));
        Assert.areEqual(Date.newInstance(2025, 3, 4), [SELECT LastActivityDate FROM Account].LastActivityDate);
    }
}
