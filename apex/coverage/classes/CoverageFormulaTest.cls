@IsTest
private class CoverageFormulaTest {
    @IsTest
    static void soqlAndFieldReadsReturnSimpleFormulas() {
        CoverageFormula__c record = new CoverageFormula__c();
        record.Name = 'Widget';
        record.Label__c = 'Desk';
        record.Qty__c = 4;
        record.Price__c = 12.5;
        record.Active__c = true;
        insert record;

        Formula.recalculateFormulas(new List<SObject>{ record });
        Assert.areEqual('Desk', record.CopyLabel__c, 'in-memory field reference');
        Assert.areEqual(50, record.Total__c, 'in-memory product');

        CoverageFormula__c found = [SELECT Id, Name, CopyLabel__c, Display__c, Total__c, Plus__c, Diff__c, Ratio__c, Band__c, ActiveLabel__c, Complex__c, LowerText__c FROM CoverageFormula__c WHERE Id = :record.Id];
        Assert.areEqual('Desk', found.CopyLabel__c, 'copied label');
        Assert.areEqual('Desk / Widget', found.Display__c, 'concatenated text');
        Assert.areEqual(50, found.Total__c, 'quantity times price');
        Assert.areEqual(16.5, found.Plus__c, 'quantity plus price');
        Assert.areEqual(8.5, found.Diff__c, 'price minus quantity');
        Assert.areEqual(3.13, found.Ratio__c, 'price divided by quantity');
        Assert.areEqual('Few', found.Band__c, 'if quantity band');
        Assert.areEqual('Yes', found.ActiveLabel__c, 'if checkbox');
        Assert.areEqual('4', found.Complex__c, 'TEXT of quantity');
        Assert.areEqual('4', found.LowerText__c, 'lowercase function and field names');
        Assert.areEqual('Desk', found.get('CopyLabel__c'), 'dynamic field read');
        Assert.isTrue(CoverageFormula__c.SObjectType.getDescribe().fields.getMap().get('Total__c').getDescribe().isCalculated(), 'formula describe');
    }

    @IsTest
    static void formulasFollowUpdatedSourceFields() {
        CoverageFormula__c record = new CoverageFormula__c();
        record.Name = 'Gadget';
        record.Label__c = 'Low';
        record.Qty__c = 12;
        record.Price__c = 3;
        record.Active__c = false;
        insert record;

        CoverageFormula__c found = [SELECT Id, Qty__c, Price__c, Band__c, Total__c FROM CoverageFormula__c WHERE Id = :record.Id];
        Assert.areEqual('Many', found.Band__c, 'quantity above ten');
        Assert.areEqual(36, found.Total__c, 'initial total');

        found.Qty__c = 2;
        found.Price__c = 8;
        update found;

        CoverageFormula__c updated = [SELECT Band__c, Total__c, ActiveLabel__c FROM CoverageFormula__c WHERE Id = :record.Id];
        Assert.areEqual('Few', updated.Band__c, 'band after update');
        Assert.areEqual(16, updated.Total__c, 'total after update');
        Assert.areEqual('No', updated.ActiveLabel__c, 'inactive label');
    }

    @IsTest
    static void blankNumbersFollowTreatBlanksAs() {
        CoverageFormula__c record = new CoverageFormula__c();
        record.Name = 'Blank';
        record.Label__c = 'Empty';
        insert record;

        CoverageFormula__c found = [SELECT Total__c, BlankTotal__c, CopyLabel__c FROM CoverageFormula__c WHERE Id = :record.Id];
        Assert.areEqual(0, found.Total__c, 'blank as zero product');
        Assert.areEqual(null, found.BlankTotal__c, 'blank as blank product');
        Assert.areEqual('Empty', found.CopyLabel__c, 'text reference');
    }
}
