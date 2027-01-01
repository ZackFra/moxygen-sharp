@IsTest
private class CoverageChildRelationshipTest {
    @IsTest
    static void customParentSubqueryReturnsChildren() {
        CoverageRollup__c parent = new CoverageRollup__c();
        parent.Name = 'Child Parent';
        insert parent;

        CoverageRollupLine__c line = new CoverageRollupLine__c();
        line.Name = 'Child Line';
        line.Parent__c = parent.Id;
        line.Amount__c = 9;
        insert line;

        CoverageRollup__c found = [SELECT Id, (SELECT Id, Name, Parent__c FROM CoverageRollupLines__r) FROM CoverageRollup__c WHERE Id = :parent.Id];
        Assert.areEqual(1, found.CoverageRollupLines__r.size(), 'custom child subquery');
        Assert.areEqual(line.Id, found.CoverageRollupLines__r[0].Id, 'child id');
        Assert.areEqual('Child Line', found.CoverageRollupLines__r[0].Name, 'child name');
        Assert.areEqual(1, found.getSObjects('CoverageRollupLines__r').size(), 'dynamic child relationship');

        Boolean described = false;
        for (Schema.ChildRelationship relationship : CoverageRollup__c.SObjectType.getDescribe().getChildRelationships()) {
            if (relationship.getRelationshipName() == 'CoverageRollupLines__r') {
                described = true;
                Assert.areEqual('CoverageRollupLine__c', relationship.getChildSObject().getDescribe().getName(), 'child object');
                Assert.areEqual('Parent__c', relationship.getField().getDescribe().getName(), 'child field');
            }
        }
        Assert.isTrue(described, 'custom parent describes the child relationship');
        Assert.areEqual('Parent__r', CoverageRollupLine__c.SObjectType.getDescribe().fields.getMap().get('Parent__c').getDescribe().getRelationshipName(), 'parent relationship name');
    }

    @IsTest
    static void accountDescribesCustomChildrenAndParentFormulaStillEvaluates() {
        Account account = new Account(Name = 'Child Account');
        insert account;

        ActivityAccountChild__c child = new ActivityAccountChild__c();
        child.Name = 'Account Child';
        child.Account__c = account.Id;
        insert child;

        Account found = [SELECT Id, (SELECT Id, Name FROM ActivityAccountChildren__r) FROM Account WHERE Id = :account.Id];
        Assert.areEqual(1, found.getSObjects('ActivityAccountChildren__r').size(), 'custom child of account');
        Assert.areEqual(child.Id, found.getSObjects('ActivityAccountChildren__r')[0].Id, 'account child id');

        CoverageFormula__c formula = new CoverageFormula__c();
        formula.Name = 'Formula Child';
        formula.Account__c = account.Id;
        insert formula;

        CoverageFormula__c stored = [SELECT AccountName__c, Account__r.Name FROM CoverageFormula__c WHERE Id = :formula.Id];
        Assert.areEqual('Child Account Triggered', stored.AccountName__c, 'parent formula still uses Account__r');
        Assert.areEqual('Child Account Triggered', stored.Account__r.Name, 'parent relationship query');
        Assert.areEqual('Account__r', CoverageFormula__c.SObjectType.getDescribe().fields.getMap().get('Account__c').getDescribe().getRelationshipName(), 'lookup parent relationship');

        Account invoices = [SELECT Id, (SELECT Id FROM Invoices__r), (SELECT Id FROM CoverageFormulas__r) FROM Account WHERE Id = :account.Id];
        Assert.areEqual(0, invoices.getSObjects('Invoices__r').size(), 'invoice child relationship is registered');
        Assert.areEqual(1, invoices.getSObjects('CoverageFormulas__r').size(), 'formula child relationship');
    }
}
