@IsTest
private class CoverageWide9BTest {
    @IsTest
    static void numericEquality() {
        insert new Account(Name = 'Acme', BillingLatitude = 1, AnnualRevenue = 5);
        Assert.areEqual(1, [SELECT COUNT() FROM Account WHERE BillingLatitude = 1.0]);
        Assert.areEqual(1, [SELECT COUNT() FROM Account WHERE BillingLatitude IN (1.0, 2.0)]);
        Assert.areEqual(0, [SELECT COUNT() FROM Account WHERE BillingLatitude NOT IN (1.0, 2.0)]);
        Assert.areEqual(0, [SELECT COUNT() FROM Account WHERE AnnualRevenue != 5.00]);
        Assert.areEqual(1, Database.query('SELECT Id FROM Account WHERE AnnualRevenue = 5.00').size());
    }

    @IsTest
    static void doubledOperator() {
        Boolean failed = false;
        try {
            Database.query('SELECT Id FROM Account WHERE Name == 34');
        } catch (QueryException e) {
            failed = true;
        }
        Assert.isTrue(failed);
    }

    @IsTest
    static void aggregateId() {
        Account a = new Account(Name = 'Acme');
        insert a;
        insert new Contact(LastName = 'Jones', AccountId = a.Id);
        AggregateResult r = [SELECT Account.Id FROM Contact GROUP BY Account.Id];
        Set<Id> ids = new Set<Id>();
        ids.add(r.id);
        Assert.isTrue(ids.contains(a.Id));
        Assert.areEqual(a.Id, r.Id);
    }

    @IsTest
    static void optionEquality() {
        List<SelectOption> a = new List<SelectOption>{ new SelectOption('0', 'x') };
        List<SelectOption> b = new List<SelectOption>{ new SelectOption('0', 'x') };
        System.assertEquals(a, b);
        Assert.isTrue(a[0] == b[0]);
        Assert.isTrue(a[0] != new SelectOption('0', 'x', true));
        Assert.isTrue(new Set<SelectOption>(a).contains(b[0]));
    }

    @IsTest
    static void reportingCycles() {
        Contact a = new Contact(LastName = 'a');
        Contact b = new Contact(LastName = 'b');
        insert new List<Contact>{ a, b };
        a.ReportsToId = a.Id;
        Database.SaveResult self = Database.update(a, false);
        Assert.areEqual(StatusCode.CIRCULAR_DEPENDENCY, self.getErrors()[0].getStatusCode());
        a.ReportsToId = b.Id;
        b.ReportsToId = a.Id;
        Database.SaveResult[] both = Database.update(new List<Contact>{ a, b }, false);
        Assert.isTrue(both[0].isSuccess());
        Assert.areEqual(StatusCode.CIRCULAR_DEPENDENCY, both[1].getErrors()[0].getStatusCode());
    }

    @IsTest
    static void documentDeleteCascades() {
        ContentVersion v = new ContentVersion(Title = 't', PathOnClient = 't.txt', VersionData = Blob.valueOf('x'));
        insert v;
        Id d = [SELECT ContentDocumentId FROM ContentVersion WHERE Id = :v.Id].ContentDocumentId;
        delete new ContentDocument(Id = d);
        Assert.areEqual(0, [SELECT COUNT() FROM ContentVersion WHERE Id = :v.Id]);
        undelete new ContentDocument(Id = d);
        Assert.areEqual(1, [SELECT COUNT() FROM ContentVersion WHERE Id = :v.Id]);
    }

    @IsTest
    static void standardApps() {
        Assert.areEqual('Sales', [SELECT Label FROM AppMenuItem WHERE Name = 'Sales'].Label);
        Assert.areEqual(1, [SELECT COUNT() FROM AppMenuItem WHERE SortOrder = 1]);
    }

    @IsTest
    static void lifeSciences() {
        MedicalInsight mi = new MedicalInsight(Name = 'n', Content = 'body', SourceType = 'MedicalInsightsTab');
        insert mi;
        Subject s = new Subject(Name = 'Area', UsageType = 'MedicalInsight');
        insert s;
        insert new SubjectAssignment(Name = 'A', AssignmentId = mi.Id, SubjectId = s.Id);
        SubjectAssignment link = [SELECT Subject.Name FROM SubjectAssignment WHERE AssignmentId = :mi.Id];
        Assert.areEqual('Area', link.Subject.Name);
        Assert.areEqual('body', [SELECT Content FROM MedicalInsight WHERE ParentMedicalInsightId = null].Content);
    }

    @IsTest
    static void resourceObjects() {
        Assert.isNotNull(Schema.getGlobalDescribe().get('Combined' + 'Attachment'));
    }

    @IsTest
    static void standardCompoundParts() {
        Contact c = new Contact(LastName = 'Geo', Wide9Spot__Latitude__s = 12.5);
        c.Wide9Spot__Longitude__s = 7.25;
        insert c;
        Contact got = [SELECT Wide9Spot__Latitude__s, Wide9Spot__Longitude__s FROM Contact WHERE Id = :c.Id];
        Assert.areEqual(12.5, got.Wide9Spot__Latitude__s);
        Assert.areEqual(7.25, got.Wide9Spot__Longitude__s);
    }

    @IsTest
    static void activityIsTask() {
        Task t = new Task(Subject = 't', Status = 'Completed');
        insert t;
        Assert.isTrue([SELECT Wide9IsTask__c FROM Task WHERE Id = :t.Id].Wide9IsTask__c);
        Event e = new Event(Subject = 'e', DurationInMinutes = 30, ActivityDateTime = System.now());
        insert e;
        Assert.isFalse([SELECT Wide9IsTask__c FROM Event WHERE Id = :e.Id].Wide9IsTask__c);
    }
}
