@IsTest
private class CoverageFormulaLogicTest {
    @IsTest
    static void caseBlankAndLogicFormulasEvaluate() {
        CoverageFormula__c populated = new CoverageFormula__c();
        populated.Name = 'Logic';
        populated.Label__c = 'Desk';
        populated.Qty__c = 4;
        populated.Price__c = 12.5;
        populated.Active__c = true;
        insert populated;

        CoverageFormula__c found = [SELECT CaseQty__c, BlankLabel__c, DefaultLabel__c, Ready__c, Flagged__c, NullQty__c, Complex__c FROM CoverageFormula__c WHERE Id = :populated.Id];
        Assert.areEqual('Four', found.CaseQty__c, 'case matches quantity');
        Assert.areEqual(false, found.BlankLabel__c, 'populated label is not blank');
        Assert.areEqual('Desk', found.DefaultLabel__c, 'blankvalue keeps a present label');
        Assert.areEqual(true, found.Ready__c, 'and requires active quantity');
        Assert.areEqual(true, found.Flagged__c, 'or matches active records');
        Assert.areEqual(false, found.NullQty__c, 'populated quantity is not null');
        Assert.areEqual('4', found.Complex__c, 'text of quantity');

        CoverageFormula__c blank = new CoverageFormula__c();
        blank.Name = 'Blank Logic';
        blank.Active__c = false;
        insert blank;

        CoverageFormula__c empty = [SELECT CaseQty__c, BlankLabel__c, DefaultLabel__c, Ready__c, Flagged__c, NullQty__c FROM CoverageFormula__c WHERE Id = :blank.Id];
        Assert.areEqual('Other', empty.CaseQty__c, 'blank quantity uses the case else result');
        Assert.areEqual(true, empty.BlankLabel__c, 'missing label is blank');
        Assert.areEqual('None', empty.DefaultLabel__c, 'blankvalue substitutes a missing label');
        Assert.areEqual(false, empty.Ready__c, 'and fails when quantity is blank');
        Assert.areEqual(false, empty.Flagged__c, 'or fails when inactive and unlabeled');
        Assert.areEqual(true, empty.NullQty__c, 'missing quantity is null');
    }

    @IsTest
    static void logicFormulasFollowUpdatedSourceFields() {
        CoverageFormula__c record = new CoverageFormula__c();
        record.Name = 'Logic Update';
        record.Label__c = 'Desk';
        record.Qty__c = 12;
        record.Active__c = false;
        insert record;

        CoverageFormula__c found = [SELECT Id, CaseQty__c, Ready__c, Flagged__c, BlankLabel__c FROM CoverageFormula__c WHERE Id = :record.Id];
        Assert.areEqual('Twelve', found.CaseQty__c, 'case matches updated quantity band');
        Assert.areEqual(false, found.Ready__c, 'inactive records are not ready');
        Assert.areEqual(true, found.Flagged__c, 'not isblank keeps a labeled inactive record flagged');
        Assert.areEqual(false, found.BlankLabel__c, 'label remains populated');

        found.Qty__c = 4;
        found.Active__c = true;
        found.Label__c = null;
        update found;

        CoverageFormula__c updated = [SELECT CaseQty__c, Ready__c, Flagged__c, BlankLabel__c, DefaultLabel__c, NullQty__c FROM CoverageFormula__c WHERE Id = :record.Id];
        Assert.areEqual('Four', updated.CaseQty__c, 'case after quantity update');
        Assert.areEqual(true, updated.Ready__c, 'and after becoming active');
        Assert.areEqual(true, updated.Flagged__c, 'or after becoming active');
        Assert.areEqual(true, updated.BlankLabel__c, 'cleared label is blank');
        Assert.areEqual('None', updated.DefaultLabel__c, 'blankvalue after clearing label');
        Assert.areEqual(false, updated.NullQty__c, 'quantity remains populated');
    }
}
