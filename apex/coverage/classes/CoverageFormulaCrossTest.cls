@IsTest
private class CoverageFormulaCrossTest {
    @IsTest
    static void parentAccountNameFormulasEvaluate() {
        Account parent = new Account(Name = 'FormulaParent Triggered');
        insert parent;

        CoverageFormula__c child = new CoverageFormula__c();
        child.Name = 'Linked';
        child.Account__c = parent.Id;
        insert child;

        Formula.recalculateFormulas(new List<SObject>{ child });
        Assert.areEqual('FormulaParent Triggered', child.AccountName__c, 'in-memory parent name');

        CoverageFormula__c found = [SELECT AccountName__c, LowerAccountName__c FROM CoverageFormula__c WHERE Id = :child.Id];
        Assert.areEqual('FormulaParent Triggered', found.AccountName__c, 'cross-object account name');
        Assert.areEqual('FormulaParent Triggered', found.LowerAccountName__c, 'lowercase relationship and field names');
        Assert.areEqual('FormulaParent Triggered', found.get('AccountName__c'), 'dynamic cross-object read');

        parent.Name = 'FormulaParent Updated';
        update parent;

        CoverageFormula__c updated = [SELECT AccountName__c FROM CoverageFormula__c WHERE Id = :child.Id];
        Assert.areEqual('FormulaParent Updated', updated.AccountName__c, 'formula follows parent name');
    }

    @IsTest
    static void missingParentFollowsBlankFormulaBehavior() {
        CoverageFormula__c orphan = new CoverageFormula__c();
        orphan.Name = 'Orphan';
        insert orphan;

        CoverageFormula__c found = [SELECT AccountName__c, LowerAccountName__c FROM CoverageFormula__c WHERE Id = :orphan.Id];
        Assert.areEqual(null, found.AccountName__c, 'blank lookup leaves parent name blank');
        Assert.areEqual(null, found.LowerAccountName__c, 'blank lookup stays blank after case normalization');
    }
}
