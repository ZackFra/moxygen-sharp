@IsTest
private class CoverageFormulaRollupTest {
    @IsTest
    static void emptyParentUsesSalesforceBlankHandling() {
        CoverageRollup__c parent = new CoverageRollup__c();
        parent.Name = 'Empty';
        insert parent;

        CoverageRollup__c found = [SELECT LineCount__c, AmountSum__c, LowestAmount__c, HighestAmount__c, OpenCount__c, EarliestDue__c, LatestDue__c, AverageAmount__c FROM CoverageRollup__c WHERE Id = :parent.Id];
        Assert.areEqual(0, found.LineCount__c, 'count with no children');
        Assert.areEqual(0, found.AmountSum__c, 'sum with no children');
        Assert.areEqual(null, found.LowestAmount__c, 'lowest with no children');
        Assert.areEqual(null, found.HighestAmount__c, 'highest with no children');
        Assert.areEqual(0, found.OpenCount__c, 'filtered count with no children');
        Assert.areEqual(null, found.EarliestDue__c, 'earliest date with no children');
        Assert.areEqual(null, found.LatestDue__c, 'latest date with no children');
        Assert.areEqual(0, found.AverageAmount__c, 'formula reads empty roll-up');
        Assert.isTrue(CoverageRollup__c.SObjectType.getDescribe().fields.getMap().get('LineCount__c').getDescribe().isCalculated(), 'roll-up describe');
    }

    @IsTest
    static void rollupsFollowChildInsertUpdateDeleteAndUndelete() {
        CoverageRollup__c parent = new CoverageRollup__c();
        parent.Name = 'Invoice';
        insert parent;

        CoverageRollupLine__c first = new CoverageRollupLine__c();
        first.Name = 'Line A';
        first.Parent__c = parent.Id;
        first.Amount__c = 10;
        first.Status__c = 'Open';
        first.Due__c = Date.newInstance(2026, 1, 10);
        insert first;

        CoverageRollupLine__c second = new CoverageRollupLine__c();
        second.Name = 'Line B';
        second.Parent__c = parent.Id;
        second.Amount__c = 4;
        second.Status__c = 'Closed';
        second.Due__c = Date.newInstance(2026, 2, 1);
        insert second;

        Formula.recalculateFormulas(new List<SObject>{ parent });
        Assert.areEqual(2, parent.LineCount__c, 'in-memory count after insert');
        Assert.areEqual(14, parent.AmountSum__c, 'in-memory sum after insert');

        CoverageRollup__c found = [SELECT LineCount__c, AmountSum__c, LowestAmount__c, HighestAmount__c, OpenCount__c, OpenAmountCount__c, ClosedOrBlankCount__c, EarliestDue__c, LatestDue__c, AverageAmount__c FROM CoverageRollup__c WHERE Id = :parent.Id];
        Assert.areEqual(2, found.LineCount__c, 'count after insert');
        Assert.areEqual(14, found.AmountSum__c, 'sum after insert');
        Assert.areEqual(4, found.LowestAmount__c, 'lowest after insert');
        Assert.areEqual(10, found.HighestAmount__c, 'highest after insert');
        Assert.areEqual(1, found.OpenCount__c, 'equals filter keeps open lines');
        Assert.areEqual(1, found.OpenAmountCount__c, 'and filters keep the open line above 5');
        Assert.areEqual(1, found.ClosedOrBlankCount__c, 'notEqual keeps the closed line');
        Assert.areEqual(Date.newInstance(2026, 1, 10), found.EarliestDue__c, 'earliest date');
        Assert.areEqual(Date.newInstance(2026, 2, 1), found.LatestDue__c, 'latest date');
        Assert.areEqual(7, found.AverageAmount__c, 'formula divides roll-up sum by count');
        Assert.areEqual(2, found.get('LineCount__c'), 'dynamic roll-up read');

        first.Amount__c = 20;
        first.Status__c = 'Closed';
        update first;

        CoverageRollup__c updated = [SELECT LineCount__c, AmountSum__c, LowestAmount__c, HighestAmount__c, OpenCount__c FROM CoverageRollup__c WHERE Id = :parent.Id];
        Assert.areEqual(2, updated.LineCount__c, 'count after update');
        Assert.areEqual(24, updated.AmountSum__c, 'sum after update');
        Assert.areEqual(4, updated.LowestAmount__c, 'lowest after update');
        Assert.areEqual(20, updated.HighestAmount__c, 'highest after update');
        Assert.areEqual(0, updated.OpenCount__c, 'filter follows updated status');

        delete second;

        CoverageRollup__c deleted = [SELECT LineCount__c, AmountSum__c, LowestAmount__c, HighestAmount__c FROM CoverageRollup__c WHERE Id = :parent.Id];
        Assert.areEqual(1, deleted.LineCount__c, 'count after delete');
        Assert.areEqual(20, deleted.AmountSum__c, 'sum after delete');
        Assert.areEqual(20, deleted.LowestAmount__c, 'lowest after delete');
        Assert.areEqual(20, deleted.HighestAmount__c, 'highest after delete');

        undelete second;

        CoverageRollup__c restored = [SELECT LineCount__c, AmountSum__c, LowestAmount__c, HighestAmount__c, OpenCount__c FROM CoverageRollup__c WHERE Id = :parent.Id];
        Assert.areEqual(2, restored.LineCount__c, 'count after undelete');
        Assert.areEqual(24, restored.AmountSum__c, 'sum after undelete');
        Assert.areEqual(4, restored.LowestAmount__c, 'lowest after undelete');
        Assert.areEqual(20, restored.HighestAmount__c, 'highest after undelete');
        Assert.areEqual(0, restored.OpenCount__c, 'filter after undelete');
    }

    @IsTest
    static void blankChildValuesFollowSumAndMinMaxRules() {
        CoverageRollup__c parent = new CoverageRollup__c();
        parent.Name = 'Blanks';
        insert parent;

        CoverageRollupLine__c valued = new CoverageRollupLine__c();
        valued.Name = 'Valued';
        valued.Parent__c = parent.Id;
        valued.Amount__c = 8;
        valued.Status__c = 'Open';
        valued.Due__c = Date.newInstance(2026, 3, 5);
        insert valued;

        CoverageRollupLine__c blank = new CoverageRollupLine__c();
        blank.Name = 'Blank';
        blank.Parent__c = parent.Id;
        blank.Status__c = 'Open';
        insert blank;

        CoverageRollup__c found = [SELECT LineCount__c, AmountSum__c, LowestAmount__c, HighestAmount__c, EarliestDue__c, LatestDue__c FROM CoverageRollup__c WHERE Id = :parent.Id];
        Assert.areEqual(2, found.LineCount__c, 'count includes blank amount');
        Assert.areEqual(8, found.AmountSum__c, 'sum treats blank amount as zero');
        Assert.areEqual(8, found.LowestAmount__c, 'lowest ignores blank amount');
        Assert.areEqual(8, found.HighestAmount__c, 'highest ignores blank amount');
        Assert.areEqual(Date.newInstance(2026, 3, 5), found.EarliestDue__c, 'earliest date ignores blank due');
        Assert.areEqual(Date.newInstance(2026, 3, 5), found.LatestDue__c, 'latest date ignores blank due');
    }

    @IsTest
    static void andFiltersAndNotEqualFollowChildValues() {
        CoverageRollup__c parent = new CoverageRollup__c();
        parent.Name = 'Filtered';
        insert parent;

        CoverageRollupLine__c openHigh = new CoverageRollupLine__c();
        openHigh.Name = 'Open High';
        openHigh.Parent__c = parent.Id;
        openHigh.Amount__c = 10;
        openHigh.Status__c = 'Open';
        insert openHigh;

        CoverageRollupLine__c openLow = new CoverageRollupLine__c();
        openLow.Name = 'Open Low';
        openLow.Parent__c = parent.Id;
        openLow.Amount__c = 4;
        openLow.Status__c = 'Open';
        insert openLow;

        CoverageRollupLine__c closed = new CoverageRollupLine__c();
        closed.Name = 'Closed';
        closed.Parent__c = parent.Id;
        closed.Amount__c = 9;
        closed.Status__c = 'Closed';
        insert closed;

        CoverageRollup__c found = [SELECT OpenAmountCount__c, ClosedOrBlankCount__c FROM CoverageRollup__c WHERE Id = :parent.Id];
        Assert.areEqual(1, found.OpenAmountCount__c, 'and filters require open status and amount above 5');
        Assert.areEqual(1, found.ClosedOrBlankCount__c, 'notEqual keeps lines whose status is not Open');
    }
}
