@IsTest
private class CoverageWide10BTest {
    static Account acct() {
        Account a = new Account(Name = 'Acme');
        insert a;
        return a;
    }

    static String code(SObject r) {
        Database.SaveResult s = Database.insert(r, false);
        return s.isSuccess() ? 'ok' : String.valueOf(s.getErrors()[0].getStatusCode());
    }

    @IsTest
    static void noteIsBackedByVersion() {
        ContentNote n = new ContentNote(Title = 'T', Content = Blob.valueOf('<p>hi <b>there</b></p>'));
        insert n;
        ContentVersion v = [SELECT FileType, Title FROM ContentVersion WHERE ContentDocumentId = :n.Id];
        Assert.areEqual('SNOTE', v.FileType);
        Assert.areEqual('hi there', [SELECT TextPreview FROM ContentNote WHERE Id = :n.Id].TextPreview);
        update new ContentNote(Id = n.Id, Title = 'U');
        Assert.areEqual('U', [SELECT Title FROM ContentDocument WHERE Id = :n.Id].Title);
    }

    @IsTest
    static void industryAccountField() {
        Account a = new Account(Name = 'H', SourceSystemIdentifier = 'X1', IsActive = true);
        insert a;
        Assert.isTrue([SELECT IsActive FROM Account WHERE Id = :a.Id].IsActive);
        Assert.areEqual('X1', [SELECT SourceSystemIdentifier FROM Account WHERE Id = :a.Id].SourceSystemIdentifier);
    }

    @IsTest
    static void serviceDefaults() {
        Account a = acct();
        insert new Entitlement(Name = 'E', AccountId = a.Id);
        Entitlement e = [SELECT Status, Type, IsPerIncident FROM Entitlement];
        Assert.areEqual('Inactive', e.Status);
        Assert.areEqual('Phone Support', e.Type);
        Assert.isFalse(e.IsPerIncident);
        insert new ServiceContract(Name = 'S', AccountId = a.Id, StartDate = Date.today().addDays(-1), Tax = 5, ShippingHandling = 3);
        ServiceContract s = [SELECT Status, GrandTotal, ApprovalStatus FROM ServiceContract];
        Assert.areEqual('Active', s.Status);
        Assert.areEqual(8, s.GrandTotal);
        Assert.areEqual('Draft', s.ApprovalStatus);
        WorkOrder w = new WorkOrder();
        insert w;
        insert new List<WorkOrderLineItem>{ new WorkOrderLineItem(WorkOrderId = w.Id), new WorkOrderLineItem(WorkOrderId = w.Id, Status = 'Closed') };
        Assert.areEqual('Low', [SELECT Priority FROM WorkOrder].Priority);
        WorkOrderLineItem l = [SELECT StatusCategory, IsClosed FROM WorkOrderLineItem WHERE LineItemNumber = '00000002'];
        Assert.areEqual('Closed', l.StatusCategory);
        Assert.isTrue(l.IsClosed);
    }

    @IsTest
    static void derivedFields() {
        Account a = acct();
        Case k = new Case(AccountId = a.Id);
        insert k;
        insert new EmailMessage(ParentId = k.Id, Subject = 's', HtmlBody = '<p>one</p><p>two<br>three</p>');
        Assert.areEqual('one\n\ntwo\nthree', [SELECT TextBody FROM EmailMessage].TextBody);
        Asset p = new Asset(Name = 'P', AccountId = a.Id);
        insert p;
        insert new Asset(Name = 'C', AccountId = a.Id, ParentId = p.Id);
        Assert.areEqual(2, [SELECT AssetLevel FROM Asset WHERE Name = 'C'].AssetLevel);
        Opportunity o = new Opportunity(Name = 'O', StageName = 'Prospecting', CloseDate = Date.today());
        insert o;
        insert new Task(WhatId = o.Id, Subject = 't', ActivityDate = Date.today().addDays(-2));
        update new Opportunity(Id = o.Id, StageName = 'Qualification');
        o = [SELECT HasOpenActivity, HasOverdueTask, LastStageChangeDate FROM Opportunity];
        Assert.isTrue(o.HasOpenActivity);
        Assert.isTrue(o.HasOverdueTask);
        Assert.isNotNull(o.LastStageChangeDate);
    }

    @IsTest
    static void campaignStatistics() {
        Campaign top = new Campaign(Name = 'Top');
        insert top;
        Campaign c = new Campaign(Name = 'C', ParentId = top.Id);
        insert c;
        insert new Opportunity(Name = 'O', CampaignId = c.Id, StageName = 'Closed Won', CloseDate = Date.today(), Amount = 100);
        Assert.areEqual(1, [SELECT NumberOfWonOpportunities FROM Campaign WHERE Id = :c.Id].NumberOfWonOpportunities);
        Assert.areEqual(100, [SELECT HierarchyAmountWonOpportunities FROM Campaign WHERE Id = :top.Id].HierarchyAmountWonOpportunities);
    }

    @IsTest
    static void integrityRules() {
        Account a = acct();
        Assert.areEqual('FIELD_INTEGRITY_EXCEPTION', code(new Campaign(Name = 'C', StartDate = Date.today(), EndDate = Date.today().addDays(-1))));
        Assert.areEqual('FIELD_INTEGRITY_EXCEPTION', code(new Contract(AccountId = a.Id, ContractTerm = -1)));
        Assert.areEqual('STRING_TOO_LONG', code(new Account(Name = 'x', Phone = '1'.repeat(41))));
        Assert.areEqual('ok', code(new Topic(Name = 'Zqx')));
        Assert.areEqual('DUPLICATE_VALUE', code(new Topic(Name = 'Zqx')));
    }

    @IsTest
    static void sharedChildViews() {
        Account a = acct();
        Task t = new Task(WhatId = a.Id, Subject = 'open', ActivityDate = Date.today());
        insert t;
        insert new Note(ParentId = a.Id, Title = 'n');
        insert new Attachment(ParentId = a.Id, Name = 'att', Body = Blob.valueOf('x'));
        Account r = [SELECT (SELECT Subject, IsTask FROM OpenActivities WHERE Subject = 'open' ORDER BY ActivityDate ASC NULLS LAST LIMIT 500),
            (SELECT Title, IsNote FROM NotesAndAttachments ORDER BY Title) FROM Account];
        Assert.isTrue(r.OpenActivities[0].IsTask);
        Assert.areEqual('att', r.NotesAndAttachments[0].Title);
        Assert.isFalse(r.NotesAndAttachments[0].IsNote);
        t.Status = 'Completed';
        update t;
        r = [SELECT (SELECT Id FROM OpenActivities WHERE Subject = 'open' ORDER BY ActivityDate ASC NULLS LAST LIMIT 500),
            (SELECT Id FROM ActivityHistories WHERE Subject = 'open' ORDER BY ActivityDate DESC NULLS LAST LIMIT 500) FROM Account];
        Assert.areEqual(0, r.OpenActivities.size());
        Assert.areEqual(t.Id, r.ActivityHistories[0].Id);
    }

    @IsTest
    static void soqlBehavior() {
        insert new List<Account>{ new Account(Name = 'a', Industry = 'Energy', AnnualRevenue = 1500.5, NumberOfEmployees = 1200),
            new Account(Name = 'b'), new Account(Name = 'c', Industry = 'Banking', AnnualRevenue = 1000, NumberOfEmployees = 3) };
        AggregateResult r = [SELECT FORMAT(SUM(AnnualRevenue)) s, FORMAT(SUM(NumberOfEmployees)) n FROM Account];
        Assert.areEqual('$2,501', r.get('s'));
        Assert.areEqual('1,203', r.get('n'));
        List<Account> rows = [SELECT Name FROM Account ORDER BY Industry DESC];
        Assert.isTrue(rows[0].Name.startsWith('a'));
        Assert.isTrue(rows[2].Name.startsWith('b'));
        insert new List<Case>{ new Case(Subject = 'a', Priority = 'Low'), new Case(Subject = 'b', Priority = 'Medium') };
        Assert.areEqual('b', [SELECT Subject FROM Case ORDER BY Priority LIMIT 1].Subject);
        String shortId = String.valueOf(rows[0].Id).left(15);
        Assert.areEqual(1, [SELECT COUNT() FROM Account WHERE Id = :shortId]);
        List<String> ids = new List<String>{ shortId };
        Assert.areEqual(1, [SELECT COUNT() FROM Account WHERE Id IN :ids]);
    }

    @IsTest
    static void badJsonNumber() {
        try {
            JSON.deserialize('["cheap"]', List<Integer>.class);
            Assert.fail('expected');
        } catch (JSONException e) {
            Assert.isNotNull(e.getMessage());
        }
    }
}
