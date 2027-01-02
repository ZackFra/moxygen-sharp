@IsTest
private class CoverageFormulaPicklistTest {
    @IsTest
    static void picklistFormulasUseIspickvalTextAndCase() {
        CoverageFormula__c openRecord = new CoverageFormula__c();
        openRecord.Name = 'Open Formula';
        openRecord.Status__c = 'Open';
        insert openRecord;

        Formula.recalculateFormulas(new List<SObject>{ openRecord });
        Assert.areEqual(true, openRecord.IsOpen__c, 'in-memory open picklist');
        Assert.areEqual('Open', openRecord.StatusText__c, 'in-memory text of picklist api value');
        Assert.areEqual('Opened', openRecord.StatusCase__c, 'in-memory case of open picklist');

        CoverageFormula__c openFound = [
            SELECT IsOpen__c, IsPending__c, StatusText__c, StatusCase__c, Status__c
            FROM CoverageFormula__c
            WHERE Id = :openRecord.Id
        ];
        Assert.areEqual(true, openFound.IsOpen__c, 'ISPICKVAL matches the open api value');
        Assert.areEqual(false, openFound.IsPending__c, 'ISPICKVAL is false for a different api value');
        Assert.areEqual('Open', openFound.StatusText__c, 'TEXT returns the picklist api value');
        Assert.areEqual('Opened', openFound.StatusCase__c, 'CASE matches the open api value');
        Assert.areEqual(true, openFound.get('IsOpen__c'), 'dynamic ISPICKVAL read');
        Assert.areEqual('Open', openFound.get('StatusText__c'), 'dynamic TEXT read');

        CoverageFormula__c pendingRecord = new CoverageFormula__c();
        pendingRecord.Name = 'Pending Formula';
        pendingRecord.Status__c = 'Pending';
        insert pendingRecord;

        CoverageFormula__c pendingFound = [
            SELECT IsOpen__c, IsPending__c, StatusText__c, StatusCase__c
            FROM CoverageFormula__c
            WHERE Id = :pendingRecord.Id
        ];
        Assert.areEqual(false, pendingFound.IsOpen__c, 'ISPICKVAL is false when the picklist is Pending');
        Assert.areEqual(true, pendingFound.IsPending__c, 'ISPICKVAL matches the Pending api value');
        Assert.areEqual('Pending', pendingFound.StatusText__c, 'TEXT returns the api value rather than the Waiting label');
        Assert.areEqual('Other', pendingFound.StatusCase__c, 'CASE uses the else result for Pending');

        CoverageFormula__c blankRecord = new CoverageFormula__c();
        blankRecord.Name = 'Blank Status';
        insert blankRecord;

        CoverageFormula__c blankFound = [
            SELECT IsOpen__c, IsPending__c, StatusText__c, StatusCase__c
            FROM CoverageFormula__c
            WHERE Id = :blankRecord.Id
        ];
        Assert.areEqual(false, blankFound.IsOpen__c, 'blank picklist is not ISPICKVAL Open');
        Assert.areEqual(false, blankFound.IsPending__c, 'blank picklist is not ISPICKVAL Pending');
        Assert.areEqual(null, blankFound.StatusText__c, 'TEXT of a blank picklist stays blank');
        Assert.areEqual('Other', blankFound.StatusCase__c, 'CASE of a blank picklist uses the else result');
    }

    @IsTest
    static void picklistFormulasFollowUpdatedStatus() {
        CoverageFormula__c record = new CoverageFormula__c();
        record.Name = 'Status Update';
        record.Status__c = 'Closed';
        insert record;

        CoverageFormula__c found = [SELECT Id, IsOpen__c, StatusText__c, StatusCase__c FROM CoverageFormula__c WHERE Id = :record.Id];
        Assert.areEqual(false, found.IsOpen__c, 'closed picklist is not open');
        Assert.areEqual('Closed', found.StatusText__c, 'TEXT of closed');
        Assert.areEqual('Closed', found.StatusCase__c, 'CASE of closed');

        found.Status__c = 'Open';
        update found;

        CoverageFormula__c updated = [SELECT IsOpen__c, StatusText__c, StatusCase__c FROM CoverageFormula__c WHERE Id = :record.Id];
        Assert.areEqual(true, updated.IsOpen__c, 'ISPICKVAL after status update');
        Assert.areEqual('Open', updated.StatusText__c, 'TEXT after status update');
        Assert.areEqual('Opened', updated.StatusCase__c, 'CASE after status update');
    }

    @IsTest
    static void multiselectIncludesAndBlankChannels() {
        CoverageFormula__c selected = new CoverageFormula__c();
        selected.Name = 'Channel Formula';
        selected.Channels__c = 'Email;Phone';
        insert selected;

        Formula.recalculateFormulas(new List<SObject>{ selected });
        Assert.areEqual(true, selected.HasEmail__c, 'in-memory INCLUDES Email');
        Assert.areEqual(false, selected.HasChat__c, 'in-memory INCLUDES Chat is false');

        CoverageFormula__c found = [SELECT HasEmail__c, HasChat__c, Channels__c FROM CoverageFormula__c WHERE Id = :selected.Id];
        Assert.areEqual(true, found.HasEmail__c, 'INCLUDES is true when Email is selected');
        Assert.areEqual(false, found.HasChat__c, 'INCLUDES is false when Chat is not selected');
        Assert.areEqual(true, found.get('HasEmail__c'), 'dynamic INCLUDES read');

        CoverageFormula__c chatOnly = new CoverageFormula__c();
        chatOnly.Name = 'Chat Formula';
        chatOnly.Channels__c = 'Chat';
        insert chatOnly;

        CoverageFormula__c chatFound = [SELECT HasEmail__c, HasChat__c FROM CoverageFormula__c WHERE Id = :chatOnly.Id];
        Assert.areEqual(false, chatFound.HasEmail__c, 'INCLUDES Email is false for Chat only');
        Assert.areEqual(true, chatFound.HasChat__c, 'INCLUDES matches the Chat api value rather than the Live Chat label');

        CoverageFormula__c blank = new CoverageFormula__c();
        blank.Name = 'Blank Channels';
        insert blank;

        CoverageFormula__c blankFound = [SELECT HasEmail__c, HasChat__c FROM CoverageFormula__c WHERE Id = :blank.Id];
        Assert.areEqual(false, blankFound.HasEmail__c, 'blank multi-select is not INCLUDES Email');
        Assert.areEqual(false, blankFound.HasChat__c, 'blank multi-select is not INCLUDES Chat');
    }

    @IsTest
    static void casesafeidReturnsEighteenCharacterIds() {
        Account parent = new Account(Name = 'Safe Id Parent');
        insert parent;

        CoverageFormula__c linked = new CoverageFormula__c();
        linked.Name = 'Safe Id Formula';
        linked.Account__c = parent.Id;
        insert linked;

        String expectedId = String.valueOf(linked.Id);
        String expectedAccountId = String.valueOf(parent.Id);
        Assert.areEqual(18, expectedId.length(), 'stored record id is 18 characters');
        Assert.areEqual(18, expectedAccountId.length(), 'stored account id is 18 characters');
        Formula.recalculateFormulas(new List<SObject>{ linked });
        Assert.areEqual(expectedId, linked.SafeId__c, 'in-memory CASESAFEID of Id');
        Assert.areEqual(expectedAccountId, linked.SafeAccountId__c, 'in-memory CASESAFEID of lookup');

        CoverageFormula__c found = [SELECT Id, Account__c, SafeId__c, SafeAccountId__c FROM CoverageFormula__c WHERE Id = :linked.Id];
        Assert.areEqual(expectedId, found.SafeId__c, 'CASESAFEID returns the 18-character record id');
        Assert.areEqual(18, found.SafeId__c.length(), 'CASESAFEID length is 18');
        Assert.areEqual(expectedAccountId, found.SafeAccountId__c, 'CASESAFEID returns the 18-character lookup id');
        Assert.areEqual(expectedId, found.get('SafeId__c'), 'dynamic CASESAFEID read');

        CoverageFormula__c blankLookup = new CoverageFormula__c();
        blankLookup.Name = 'Blank Lookup Id';
        insert blankLookup;

        CoverageFormula__c blankFound = [SELECT SafeId__c, SafeAccountId__c FROM CoverageFormula__c WHERE Id = :blankLookup.Id];
        Assert.areEqual(String.valueOf(blankLookup.Id), blankFound.SafeId__c, 'CASESAFEID still converts a present record id');
        Assert.areEqual(null, blankFound.SafeAccountId__c, 'CASESAFEID of a blank lookup stays blank');
    }

    @IsTest
    static void beginsAndContainsMatchTextFields() {
        CoverageFormula__c desk = new CoverageFormula__c();
        desk.Name = 'Desk Formula';
        desk.Label__c = 'Desk Lamp';
        insert desk;

        Formula.recalculateFormulas(new List<SObject>{ desk });
        Assert.areEqual(true, desk.BeginsLabel__c, 'in-memory BEGINS');
        Assert.areEqual(true, desk.ContainsLabel__c, 'in-memory CONTAINS');

        CoverageFormula__c found = [SELECT BeginsLabel__c, ContainsLabel__c FROM CoverageFormula__c WHERE Id = :desk.Id];
        Assert.areEqual(true, found.BeginsLabel__c, 'BEGINS matches a Desk prefix');
        Assert.areEqual(true, found.ContainsLabel__c, 'CONTAINS matches esk inside Desk');
        Assert.areEqual(true, found.get('BeginsLabel__c'), 'dynamic BEGINS read');

        CoverageFormula__c other = new CoverageFormula__c();
        other.Name = 'Other Formula';
        other.Label__c = 'Chair';
        insert other;

        CoverageFormula__c otherFound = [SELECT BeginsLabel__c, ContainsLabel__c FROM CoverageFormula__c WHERE Id = :other.Id];
        Assert.areEqual(false, otherFound.BeginsLabel__c, 'BEGINS is false when the text does not start with Desk');
        Assert.areEqual(false, otherFound.ContainsLabel__c, 'CONTAINS is false when esk is absent');

        CoverageFormula__c blank = new CoverageFormula__c();
        blank.Name = 'Blank Label Formula';
        insert blank;

        CoverageFormula__c blankFound = [SELECT BeginsLabel__c, ContainsLabel__c FROM CoverageFormula__c WHERE Id = :blank.Id];
        Assert.areEqual(false, blankFound.BeginsLabel__c, 'BEGINS is false for a blank text field');
        Assert.areEqual(false, blankFound.ContainsLabel__c, 'CONTAINS is false for a blank text field');
    }
}
