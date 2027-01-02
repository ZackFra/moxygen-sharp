@IsTest
private class CoverageAssignmentRuleTest {
    static Database.DMLOptions byDefault() {
        Database.DMLOptions o = new Database.DMLOptions();
        o.assignmentRuleHeader.useDefaultRule = true;
        o.optAllOrNone = true;
        return o;
    }

    static Database.DMLOptions byId(String id) {
        Database.DMLOptions o = new Database.DMLOptions();
        o.assignmentRuleHeader.assignmentRuleId = id;
        o.optAllOrNone = true;
        return o;
    }

    static Id queue(String name) {
        return [SELECT Id FROM Group WHERE Type = 'Queue' AND DeveloperName = :name].Id;
    }

    static Id owner(Id caseId) {
        return [SELECT OwnerId FROM Case WHERE Id = :caseId].OwnerId;
    }

    static Id rule(String name) {
        return [SELECT Id FROM AssignmentRule WHERE Name = :name].Id;
    }

    @IsTest static void rulesAreQueryable() {
        AssignmentRule active = [SELECT Id, Name, SobjectType, Active, CreatedDate FROM AssignmentRule WHERE SobjectType = 'Case' AND Active = true];
        System.assertEquals('Case Routing', active.Name);
        System.assertEquals('Case', active.SobjectType);
        System.assertEquals(true, active.Active);
        System.assert(String.valueOf(active.Id).startsWith('01Q'));
        System.assertEquals(3, [SELECT COUNT() FROM AssignmentRule]);
        System.assertEquals(null, new Database.DMLOptions().assignmentRuleHeader.useDefaultRule);
    }

    @IsTest static void onlyRunsWhenRequested() {
        Case plain = new Case(Subject = 'route', Priority = 'High');
        Case asked = new Case(Subject = 'route', Priority = 'High');
        asked.setOptions(byDefault());
        insert new List<Case>{ asked, plain };
        System.assertEquals(queue('Route_A'), owner(asked.Id));
        System.assertEquals(UserInfo.getUserId(), owner(plain.Id));
    }

    @IsTest static void criteriaAndFormulas() {
        User u = new User(LastName = 'Router', Alias = 'router', Email = 'router@example.com', Username = 'router.assign@example.com',
            TimeZoneSidKey = 'GMT', LocaleSidKey = 'en_US', EmailEncodingKey = 'UTF-8', LanguageLocaleKey = 'en_US',
            ProfileId = [SELECT Id FROM Profile WHERE Name = 'Standard User'].Id);
        System.runAs(new User(Id = UserInfo.getUserId())) { insert u; }
        List<Case> cases = new List<Case>{
            new Case(Subject = 'route', Priority = 'High', OwnerId = UserInfo.getUserId()),
            new Case(Subject = 'route', Priority = 'Low'),
            new Case(Subject = 'other'),
            new Case(Subject = 'a person'),
            new Case(Subject = 'unmatched', OwnerId = queue('Route_A'))
        };
        Database.insert(cases, byDefault());
        System.assertEquals(queue('Route_A'), owner(cases[0].Id));
        System.assertEquals(queue('Route_B'), owner(cases[1].Id));
        System.assertEquals(queue('Route_B'), owner(cases[2].Id));
        System.assertEquals(u.Id, owner(cases[3].Id));
        System.assertEquals(UserInfo.getUserId(), owner(cases[4].Id));
    }

    @IsTest static void explicitRuleId() {
        Case a = new Case(Subject = 'unmatched');
        Database.insert(a, byId(rule('Dormant Routing')));
        System.assertEquals(queue('Route_A'), owner(a.Id));
        Case b = new Case(Subject = 'route');
        Database.insert(b, byId(rule('Lead Routing')));
        System.assertEquals(UserInfo.getUserId(), owner(b.Id));
        Case c = new Case(Subject = 'route');
        Database.insert(c, byId('01Q000000000001'));
        System.assertEquals(UserInfo.getUserId(), owner(c.Id));
    }

    @IsTest static void leadsAndUpdates() {
        Lead l = new Lead(LastName = 'L', Company = 'Routed Co');
        Database.insert(l, byDefault());
        Lead got = [SELECT OwnerId, Owner.Name FROM Lead WHERE Id = :l.Id];
        System.assertEquals(queue('Route_B'), got.OwnerId);
        System.assertEquals('Route B', got.Owner.Name);

        Case c = new Case(Subject = 'unmatched');
        insert c;
        Database.update(new Case(Id = c.Id, Subject = 'other'), byDefault());
        System.assertEquals(queue('Route_B'), owner(c.Id));
    }

    @IsTest static void assignmentRefiresUpdateTriggers() {
        insert new Case(Subject = 'route-log');
        AssignmentRuleLog.seen.clear();
        Database.insert(new Case(Subject = 'route-log'), byDefault());
        System.assertEquals('BEFORE_INSERT:005 AFTER_INSERT:005 BEFORE_UPDATE:00G<005 AFTER_UPDATE:00G<005', String.join(AssignmentRuleLog.seen, ' '));
    }

    @IsTest static void queueOwnedTask() {
        Task t = new Task(Subject = 'queued', OwnerId = queue('Route_A'));
        insert t;
        Task got = [SELECT OwnerId, Owner.Name FROM Task WHERE Id = :t.Id];
        System.assertEquals('Route A', got.Owner.Name);
    }

    @IsTest static void case() {
        System.assert(true);
    }
}
