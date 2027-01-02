@IsTest
private class CoverageStandardDefaultsTest {
    @IsTest static void opportunityFollowsStage() {
        Opportunity o = new Opportunity(Name = 'o', StageName = 'Needs Analysis', CloseDate = Date.newInstance(2025, 5, 1), Amount = 1000);
        insert o;
        Opportunity q = [SELECT IsWon, IsClosed, Probability, ForecastCategoryName, ExpectedRevenue, FiscalYear, FiscalQuarter, Fiscal, IsPrivate FROM Opportunity WHERE Id = :o.Id];
        Assert.areEqual('false|false|20|Pipeline', q.IsWon + '|' + q.IsClosed + '|' + q.Probability + '|' + q.ForecastCategoryName);
        Assert.areEqual(200, q.ExpectedRevenue);
        Assert.areEqual('2025|2|2025 2|false', q.FiscalYear + '|' + q.FiscalQuarter + '|' + q.Fiscal + '|' + q.IsPrivate);
        update new Opportunity(Id = o.Id, StageName = 'Closed Won');
        q = [SELECT IsWon, IsClosed, Probability, ForecastCategory FROM Opportunity WHERE Id = :o.Id];
        Assert.isTrue(q.IsWon && q.IsClosed);
        Assert.areEqual(100, q.Probability);
        Assert.areEqual('Closed', q.ForecastCategory);
        update new Opportunity(Id = o.Id, StageName = 'Closed Lost', Probability = 33);
        q = [SELECT Probability, ForecastCategory FROM Opportunity WHERE Id = :o.Id];
        Assert.areEqual(33, q.Probability);
        Assert.areEqual('Omitted', q.ForecastCategory);
        Assert.areEqual(75, [SELECT DefaultProbability FROM OpportunityStage WHERE ApiName = 'Proposal/Price Quote'].DefaultProbability);
    }

    @IsTest static void standardDefaults() {
        Lead l = new Lead(LastName = 'L', Company = 'C');
        insert l;
        l = [SELECT Status, IsConverted, IsUnreadByOwner FROM Lead WHERE Id = :l.Id];
        Assert.areEqual('Open - Not Contacted false true', l.Status + ' ' + l.IsConverted + ' ' + l.IsUnreadByOwner);
        Case c = new Case(Subject = 's');
        insert c;
        c = [SELECT Status, Priority, IsEscalated FROM Case WHERE Id = :c.Id];
        Assert.areEqual('New Medium false', c.Status + ' ' + c.Priority + ' ' + c.IsEscalated);
        c.Status = 'Closed';
        update c;
        Assert.isNotNull([SELECT ClosedDate FROM Case WHERE Id = :c.Id].ClosedDate);
        c.Status = 'New';
        update c;
        Assert.isNull([SELECT ClosedDate FROM Case WHERE Id = :c.Id].ClosedDate);
        Task t = new Task(Subject = 's', Status = 'Completed', Priority = 'High');
        insert t;
        t = [SELECT IsHighPriority, TaskSubtype, CompletedDateTime FROM Task WHERE Id = :t.Id];
        Assert.isTrue(t.IsHighPriority);
        Assert.areEqual('Task', t.TaskSubtype);
        Assert.isNotNull(t.CompletedDateTime);
        Event e = new Event(Subject = 's', StartDateTime = Datetime.now(), DurationInMinutes = 30);
        insert e;
        e = [SELECT EventSubtype, ShowAs, IsAllDayEvent FROM Event WHERE Id = :e.Id];
        Assert.areEqual('Event Busy false', e.EventSubtype + ' ' + e.ShowAs + ' ' + e.IsAllDayEvent);
    }

    @IsTest static void concatenation() {
        Account a = new Account(Name = 'a');
        Assert.areEqual('null|null', a.Industry + '|' + a.NumberOfEmployees);
        String s = 'x';
        s += a.Industry;
        Assert.areEqual('xnull', s);
        Date d = Date.newInstance(2024, 1, 2);
        Object v = d;
        Assert.areEqual('2024-01-02', String.valueOf(d));
        Assert.areEqual('2024-01-02 00:00:00', String.valueOf(v));
        Assert.areEqual('2024-01-02 00:00:00', '' + d);
        Assert.areEqual('true!', (1 < 2) + '!');
    }

    @IsTest static void edgeCases() {
        Assert.areEqual('02:01:00.000Z|23:00:00.000Z', Time.newInstance(25, 61, 0, 0) + '|' + Time.newInstance(-1, 0, 0, 0));
        Assert.areEqual(-2147483647 - 1, Math.abs(-2147483647 - 1));
        try { Integer.valueOf(' 12'); Assert.fail(); } catch (TypeException e) { Assert.areEqual('Invalid integer:  12', e.getMessage()); }
        try { Decimal.valueOf('1,000'); Assert.fail(); } catch (TypeException e) { Assert.areEqual('Invalid decimal: 1,000', e.getMessage()); }
        try { 'abc'.substring(2, 1); Assert.fail(); } catch (StringException e) { Assert.areEqual('Ending position out of bounds: 1', e.getMessage()); }
        try { new Map<Id, Account>(new List<Account>{ new Account() }); Assert.fail(); } catch (ListException e) { Assert.areEqual('Row with null Id at index: 0', e.getMessage()); }
        try { Database.query('SELECT Id FROM Account LIMIT 1 OFFSET 2001'); Assert.fail(); } catch (QueryException e) { Assert.areEqual('Maximum SOQL offset allowed for apiName Account is 2000', e.getMessage()); }
        Database.SaveResult r = Database.insert(new Contact(LastName = 'x', Email = 'bad'), false);
        Assert.areEqual('Email: invalid email address: bad', r.getErrors()[0].getMessage());
    }
}
