@IsTest
private class CoverageWide11BTest {
    static Account acct(String n) {
        Account a = new Account(Name = n);
        insert a;
        return a;
    }

    static Contact person(Id accountId, String email) {
        Contact c = new Contact(LastName = 'P', AccountId = accountId, Email = email);
        insert c;
        return c;
    }

    static String code(List<Database.Error> errors) {
        return String.valueOf(errors[0].getStatusCode());
    }

    @IsTest
    static void duplicateGroupMemberReusesId() {
        Group g = new Group(Name = 'G11');
        insert g;
        List<GroupMember> l = new List<GroupMember>{
            new GroupMember(GroupId = g.Id, UserOrGroupId = UserInfo.getUserId()),
            new GroupMember(GroupId = g.Id, UserOrGroupId = UserInfo.getUserId())
        };
        insert l;
        Assert.areEqual(l[0].Id, l[1].Id);
        GroupMember again = new GroupMember(GroupId = g.Id, UserOrGroupId = UserInfo.getUserId());
        Assert.areEqual(l[0].Id, Database.insert(again).getId());
        Assert.areEqual(1, [SELECT COUNT() FROM GroupMember WHERE GroupId = :g.Id]);
    }

    @IsTest
    static void deleteClearsParentLookups() {
        Account a = acct('A');
        Account b = new Account(Name = 'B', ParentId = a.Id);
        insert b;
        delete a;
        Assert.isNull([SELECT ParentId FROM Account WHERE Id = :b.Id].ParentId);
        undelete a;
        Assert.areEqual(a.Id, [SELECT ParentId FROM Account WHERE Id = :b.Id].ParentId);
        Contact c = person(null, null);
        Contact d = new Contact(LastName = 'D', ReportsToId = c.Id);
        insert d;
        delete c;
        Assert.isNull([SELECT ReportsToId FROM Contact WHERE Id = :d.Id].ReportsToId);
    }

    @IsTest
    static void rollupOrder() {
        insert new List<Account>{ new Account(Name = 'a', Site = 'y', NumberOfEmployees = 2), new Account(Name = 'b', Site = 'x', NumberOfEmployees = 1) };
        List<AggregateResult> one = [SELECT GROUPING(Site) g FROM Account GROUP BY ROLLUP(Site)];
        Assert.areEqual(1, one[0].get('g'));
        List<AggregateResult> cube = [SELECT GROUPING(Site) g, GROUPING(NumberOfEmployees) h FROM Account GROUP BY CUBE(Site, NumberOfEmployees)];
        Assert.areEqual(1, cube[0].get('g'));
        Assert.areEqual(1, cube[0].get('h'));
        String seen = '';
        for (AggregateResult r : [SELECT Site k, GROUPING(Site) g, GROUPING(NumberOfEmployees) h FROM Account GROUP BY ROLLUP(Site, NumberOfEmployees)]) {
            seen += r.get('k') + '' + r.get('g') + r.get('h') + ' ';
        }
        Assert.areEqual('x00 x01 y00 y01 null11 ', seen);
        List<AggregateResult> none = [SELECT COUNT(Id) c FROM Account WHERE Site = 'none' GROUP BY ROLLUP(Site)];
        Assert.areEqual(1, none.size());
        Assert.areEqual(0, none[0].get('c'));
    }

    @IsTest
    static void typeofParents() {
        Account a = acct('A');
        Contact c = person(a.Id, 'jo@x.com');
        Task t = new Task(WhoId = c.Id, WhatId = a.Id, Subject = 'w11');
        insert t;
        Task r = [SELECT TYPEOF What WHEN Account THEN Name, Phone END, TYPEOF Who WHEN Contact THEN Email END, Subject FROM Task WHERE Id = :t.Id];
        Assert.isTrue(r.What.isSet('Phone'));
        Assert.isFalse(r.What.getPopulatedFieldsAsMap().containsKey('Phone'));
        Assert.isTrue(String.valueOf(r.What).startsWith('Account:{Id='));
        Assert.areEqual('jo@x.com', r.Who.Email);
        Assert.areEqual('w11', r.Subject);
    }

    @IsTest
    static void partnerAndMemberStatus() {
        Account a = acct('A');
        Account b = acct('B');
        insert new Partner(AccountFromId = a.Id, AccountToId = b.Id);
        SObject p = Database.query('SELECT IsPrimary FROM Partner WHERE AccountFromId = \'' + a.Id + '\'');
        Assert.areEqual(false, p.get('IsPrimary'));
        Campaign e = new Campaign(Name = 'C');
        insert e;
        insert new CampaignMemberStatus(CampaignId = e.Id, Label = 'X', IsDefault = true, HasResponded = true);
        insert new CampaignMember(CampaignId = e.Id, ContactId = person(a.Id, null).Id, Status = 'Bogus');
        CampaignMember m = [SELECT Status, HasResponded FROM CampaignMember];
        Assert.areEqual('X', m.Status);
        Assert.isTrue(m.HasResponded);
    }

    @IsTest
    static void aggregateDetails() {
        insert new List<Contact>{
            new Contact(LastName = '1', Birthdate = Date.newInstance(2000, 3, 31), DoNotCall = true),
            new Contact(LastName = '2', Birthdate = Date.newInstance(2001, 7, 1)),
            new Contact(LastName = '3')
        };
        Assert.areEqual(false, [SELECT DoNotCall k FROM Contact GROUP BY DoNotCall ORDER BY DoNotCall][0].get('k'));
        Assert.areEqual(13, [SELECT WEEK_IN_YEAR(Birthdate) w FROM Contact WHERE LastName = '1' GROUP BY WEEK_IN_YEAR(Birthdate)][0].get('w'));
        Assert.areEqual(2, [SELECT COUNT() FROM Contact WHERE CALENDAR_YEAR(Birthdate) IN (2000, 2001)]);
        Assert.areEqual(2, [SELECT COUNT() FROM Contact WHERE CALENDAR_YEAR(Birthdate) NOT IN (2000, 2005)]);
        Set<Integer> years = new Set<Integer>{ 2000, 2005 };
        Assert.areEqual(1, [SELECT COUNT() FROM Contact WHERE CALENDAR_YEAR(Birthdate) IN :years]);
        String msg;
        try { Database.query('SELECT SUM(Name) FROM Account'); } catch (QueryException e) { msg = e.getMessage(); }
        Assert.areEqual('field Name does not support aggregate operator SUM', msg);
        try { Database.countQuery('SELECT COUNT() FROM Event WHERE ActivityDateTime = 2030-01-01'); } catch (QueryException e) { msg = e.getMessage(); }
        Assert.isTrue(msg.contains('must be of type dateTime'), msg);
    }

    @IsTest
    static void fixedSearch() {
        Account a = acct('Zebra');
        Account b = acct('Zebra2');
        Test.setFixedSearchResults(new List<Id>{ a.Id, b.Id });
        delete b;
        List<SObject> found = [FIND 'Zebra' RETURNING Account(Name)][0];
        Assert.areEqual(1, found.size());
        Assert.areEqual(2, found[0].getPopulatedFieldsAsMap().size());
        Boolean failed = false;
        try { Search.query('FIND {Zebra} RETURNING Account(Nope)'); } catch (QueryException e) { failed = true; }
        Assert.isTrue(failed);
    }

    @IsTest
    static void upsertByExternalId() {
        person(null, 'jo@x.com');
        person(null, 'jo@x.com');
        Assert.areEqual('DUPLICATE_EXTERNAL_ID', code(Database.upsert(new Contact(Email = 'jo@x.com', LastName = 'N'), Contact.Email, false).getErrors()));
        Assert.areEqual('MISSING_ARGUMENT', code(Database.upsert(new Contact(LastName = 'N'), Contact.Email, false).getErrors()));
        List<Database.UpsertResult> rs = Database.upsert(new List<Contact>{
            new Contact(Email = 'n@x.com', LastName = '1'), new Contact(Email = 'N@x.com', LastName = '2'), new Contact(Email = 'm@x.com', LastName = '3')
        }, Contact.Email, false);
        Assert.areEqual('DUPLICATE_VALUE', code(rs[0].getErrors()));
        Assert.areEqual('DUPLICATE_VALUE', code(rs[1].getErrors()));
        Assert.isTrue(rs[2].isSuccess());
        Account none;
        String msg;
        try { upsert none; } catch (NullPointerException e) { msg = e.getMessage(); }
        Assert.areEqual('Attempted to upsert a null list', msg);
    }

    @IsTest
    static void deleteAndUndeleteEdges() {
        Account a = acct('A');
        Contact c = person(a.Id, null);
        List<Database.DeleteResult> ds = Database.delete(new List<Id>{ a.Id, c.Id }, false);
        Assert.isTrue(ds[0].isSuccess());
        Assert.areEqual('ENTITY_IS_DELETED', code(ds[1].getErrors()));
        Assert.areEqual('UNDELETE_FAILED', code(Database.undelete(c, false).getErrors()));
        List<Database.UndeleteResult> us = Database.undelete(new List<Id>{ a.Id, a.Id }, false);
        Assert.isTrue(us[0].isSuccess() && us[1].isSuccess());
        Assert.areEqual(1, [SELECT COUNT() FROM Contact]);
    }

    @IsTest
    static void mergeEdges() {
        List<Account> l = new List<Account>{ new Account(Name = 'a'), new Account(Name = 'b'), new Account(Name = 'c'), new Account(Name = 'd') };
        insert l;
        Account a = l[0];
        Assert.areEqual('LIMIT_EXCEEDED', code(Database.merge(a, new List<Account>{ l[1], l[2], l[3] }, false)[0].getErrors()));
        update new Account(Id = a.Id, ParentId = l[1].Id);
        Assert.areEqual('CIRCULAR_DEPENDENCY', code(Database.merge(a, l[1].Id, false).getErrors()));
        delete l[2];
        Assert.areEqual('ENTITY_IS_DELETED', code(Database.merge(a, l[2].Id, false).getErrors()));
        Account d = l[3];
        merge new Account(Id = a.Id, Site = 'Z') d;
        Assert.areEqual('Z', [SELECT Site FROM Account WHERE Id = :a.Id].Site);
        Assert.areEqual(a.Id, [SELECT MasterRecordId FROM Account WHERE Id = :d.Id ALL ROWS].MasterRecordId);
        undelete d;
        Assert.isNull([SELECT MasterRecordId FROM Account WHERE Id = :d.Id].MasterRecordId);

        Contact x = person(a.Id, null);
        Contact y = person(a.Id, null);
        Campaign e = new Campaign(Name = 'C');
        insert e;
        insert new List<CampaignMember>{ new CampaignMember(CampaignId = e.Id, ContactId = x.Id), new CampaignMember(CampaignId = e.Id, ContactId = y.Id) };
        merge x y;
        Assert.areEqual(1, [SELECT COUNT() FROM CampaignMember]);
    }
}
