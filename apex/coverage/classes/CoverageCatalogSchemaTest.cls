@IsTest
private class CoverageCatalogSchemaTest {
    private class LoyaltyProgram {
        public String mine = 'user';
    }

    @IsTest
    static void catalogObjectsRoundTrip() {
        Account acct = new Account(Name = 'Acme Triggered');
        insert acct;
        CareProgram program = new CareProgram(Name = 'Wellness', ProgramSponsor = 'Sponsor', TargetEnrolleeCount = 5);
        insert program;
        CareProgramEnrollee enrollee = new CareProgramEnrollee(Name = 'E1', CareProgramId = program.Id, AccountId = acct.Id);
        insert enrollee;

        Assert.areEqual('0Ze', CareProgram.SObjectType.getDescribe().getKeyPrefix(), 'prefix');
        Assert.areEqual(CareProgram.SObjectType, program.Id.getSObjectType(), 'type from id');
        Assert.areEqual(Schema.DisplayType.INTEGER, CareProgram.TargetEnrolleeCount.getDescribe().getType(), 'field type');

        careprogram found = [SELECT ProgramSponsor, TargetEnrolleeCount, (SELECT Name FROM CareProgramEnrollees) FROM careprogram WHERE Id = :program.Id];
        Assert.areEqual('Sponsor', found.programsponsor, 'field');
        Assert.areEqual(5, found.TargetEnrolleeCount, 'integer');
        Assert.areEqual(1, found.CareProgramEnrollees.size(), 'children');

        CareProgramEnrollee e = [SELECT CareProgram.ProgramSponsor, Account.Name FROM CareProgramEnrollee WHERE Id = :enrollee.Id];
        Assert.areEqual('Sponsor', e.CareProgram.ProgramSponsor, 'parent');
        Assert.areEqual('Acme Triggered', e.Account.Name, 'builtin parent');
    }

    @IsTest
    static void builtinObjectsGainCatalogFields() {
        Account acct = new Account(Name = 'Ada', PersonTitle = 'Countess');
        acct.personEmail = 'ada@example.com';
        insert acct;
        Account found = [SELECT PersonTitle, PersonEmail FROM Account WHERE Id = :acct.Id];
        Assert.areEqual('Countess', found.PersonTitle, 'initializer');
        Assert.areEqual('ada@example.com', found.PersonEmail, 'assignment');

        WorkOrder wo = new WorkOrder(Subject = 'Fix');
        insert wo;
        insert new WorkorderLineItem(WorkorderId = wo.Id, Quantity = 2);
        WorkOrder parent = [SELECT Id, (SELECT Quantity FROM WorkOrderLineItems) FROM WorkOrder WHERE Id = :wo.Id];
        Assert.areEqual(2, parent.WorkOrderLineItems[0].Quantity, 'child on builtin');
    }

    @IsTest
    static void clashesKeepBothMeanings() {
        Site s = new Site(Name = 'Portal', MasterLabel = 'Portal');
        Assert.areEqual('Portal', s.MasterLabel, 'site record');
        Assert.areEqual('local', Site.getName(), 'system site');
        List<Site> sites = [SELECT Id FROM Site];
        Assert.areEqual(0, sites.size(), 'site query');
        Assert.areEqual('Site', Schema.Site.SObjectType.getDescribe().getName(), 'site token');

        LoyaltyProgram mine = new LoyaltyProgram();
        Assert.areEqual('user', mine.mine, 'user class');
        Schema.LoyaltyProgram theirs = new Schema.LoyaltyProgram(Name = 'Gold', IsPrimary = true);
        Assert.areEqual(true, theirs.IsPrimary, 'qualified record');
    }

    @IsTest
    static void unreferencedObjectsResolveLazily() {
        Schema.SObjectType t = ((SObject) Type.forName('Schema.' + 'Clinical' + 'Encounter').newInstance()).getSObjectType();
        Assert.areEqual('ClinicalEncounter', t.getDescribe().getName(), 'lazy type');
        List<SObject> rows = Database.query('SELECT Id FROM ' + 'Clinical' + 'Encounter');
        Assert.areEqual(0, rows.size(), 'lazy query');
    }

    @IsTest
    static void projectSchemaFile() {
        Account acct = new Account(Name = 'Acme Triggered', pkg__Tier__c = 3);
        insert acct;
        CoverageEditionThing thing = new CoverageEditionThing(Name = 'T', Score = 1.5, Stage = 'Alpha', AccountId = acct.Id);
        insert thing;
        CoverageEditionThing found = [SELECT Score, Account.Name FROM CoverageEditionThing];
        Assert.areEqual(1.5, found.Score, 'score');
        Assert.areEqual('Acme Triggered', found.Account.Name, 'lookup');
        Assert.areEqual(2, CoverageEditionThing.Stage.getDescribe().getPicklistValues().size(), 'picklist');

        insert new pkg__Gadget__c(Name = 'G', pkg__Weight__c = 4, pkg__Active__c = true, pkg__Owner__c = acct.Id);
        Account a = [SELECT pkg__Tier__c, (SELECT pkg__Weight__c, pkg__Active__c FROM pkg__Gadgets__r) FROM Account WHERE Id = :acct.Id];
        Assert.areEqual(3, a.pkg__Tier__c, 'managed field');
        Assert.areEqual(4, a.pkg__Gadgets__r[0].pkg__Weight__c, 'managed child');
        Assert.isTrue(a.pkg__Gadgets__r[0].pkg__Active__c, 'managed checkbox');
    }

    @IsTest
    static void metadataInference() {
        CoverageInferredThing thing = new CoverageInferredThing(Name = 'I', InferredRating = 7);
        insert thing;
        CoverageInferredThing found = [SELECT InferredRating FROM CoverageInferredThing];
        Assert.areEqual(7, found.InferredRating, 'inferred field');
    }
}
