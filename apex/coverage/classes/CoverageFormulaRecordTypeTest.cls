@IsTest
private class CoverageFormulaRecordTypeTest {
    @IsTest
    static void recordTypeFormulasAndParentQueryEvaluate() {
        RecordType formulaType = [
            SELECT Id, Name, DeveloperName
            FROM RecordType
            WHERE DeveloperName = 'CoverageFormula' AND SobjectType = 'CoverageFormula__c'
            LIMIT 1
        ];
        Assert.areEqual('Coverage Formula', formulaType.Name, 'record type label');
        Assert.areEqual('CoverageFormula', formulaType.DeveloperName, 'record type developer name');

        CoverageFormula__c record = new CoverageFormula__c(
            Name = 'Typed Formula',
            RecordTypeId = formulaType.Id
        );
        insert record;

        Formula.recalculateFormulas(new List<SObject>{ record });
        Assert.areEqual('Coverage Formula', record.RecordTypeName__c, 'in-memory record type name');
        Assert.areEqual('CoverageFormula', record.RecordTypeDeveloper__c, 'in-memory record type developer name');

        CoverageFormula__c found = [
            SELECT RecordTypeName__c, RecordTypeDeveloper__c, RecordType.Name, RecordType.DeveloperName
            FROM CoverageFormula__c
            WHERE Id = :record.Id
        ];
        Assert.areEqual('Coverage Formula', found.RecordTypeName__c, 'formula record type name');
        Assert.areEqual('CoverageFormula', found.RecordTypeDeveloper__c, 'formula record type developer name');
        Assert.areEqual('Coverage Formula', found.RecordType.Name, 'parent record type name');
        Assert.areEqual('CoverageFormula', found.RecordType.DeveloperName, 'parent record type developer name');
        Assert.areEqual('Coverage Formula', found.get('RecordTypeName__c'), 'dynamic formula read');
    }

    @IsTest
    static void blankRecordTypeUsesDefaultMapping() {
        Id defaultId = CoverageFormula__c.SObjectType.getDescribe().getRecordTypeInfosByDeveloperName().get('Master').getRecordTypeId();
        CoverageFormula__c record = new CoverageFormula__c(Name = 'Default Formula');
        insert record;

        CoverageFormula__c found = [
            SELECT RecordTypeId, RecordTypeName__c, RecordTypeDeveloper__c
            FROM CoverageFormula__c
            WHERE Id = :record.Id
        ];
        Assert.areEqual(defaultId, found.RecordTypeId, 'insert without a record type uses the default mapping');
        Assert.areEqual('Master', found.RecordTypeName__c, 'default record type name formula');
        Assert.areEqual('Master', found.RecordTypeDeveloper__c, 'default record type developer formula');
    }
}
