@IsTest
private class CoverageRecordTypePicklistTest {
    @IsTest
    static void fieldDescribeReturnsUnionOfIndustryValues() {
        List<Schema.PicklistEntry> industries = Account.Industry.getDescribe().getPicklistValues();
        Assert.areEqual(33, industries.size(), 'industry union size');
        Assert.areEqual('Agriculture', industries[0].getValue(), 'first industry value');
        Assert.areEqual('Agriculture', industries[0].getLabel(), 'first industry label');
        Assert.isTrue(industries[0].isActive(), 'industry value active');
        Assert.areEqual('Tech', industries[32].getValue(), 'second industry value');
        Assert.areEqual('Finance', industries[14].getValue(), 'third industry value');
    }

    @IsTest
    static void businessRecordTypeIndustryValuesAndDefault() {
        Id businessId = Account.SObjectType.getDescribe().getRecordTypeInfosByDeveloperName().get('Business').getRecordTypeId();
        ConnectApi.PicklistValuesCollection collection = ConnectApi.RecordUi.getPicklistValuesByRecordType('Account', businessId);
        ConnectApi.PicklistValues industry = collection.picklistFieldValues.get('Industry');

        Assert.isNotNull(industry, 'business industry picklist loaded');
        Assert.areEqual(2, industry.values.size(), 'business industry assigned values');
        Assert.areEqual('Agriculture', industry.values[0].value, 'business first value');
        Assert.areEqual('Tech', industry.values[1].value, 'business second value');
        Assert.areEqual('Agriculture', industry.defaultValue.value, 'business industry default');
        Assert.areEqual('Agriculture', industry.defaultValue.label, 'business default label');
        Assert.isFalse(containsValue(industry.values, 'Finance'), 'finance is not assigned to business');
    }

    @IsTest
    static void legacyRecordTypeIndustryValuesAndDefault() {
        Id legacyId = Account.SObjectType.getDescribe().getRecordTypeInfosByDeveloperName().get('Legacy').getRecordTypeId();
        ConnectApi.PicklistValuesCollection collection = ConnectApi.RecordUi.getPicklistValuesByRecordType('Account', String.valueOf(legacyId));
        ConnectApi.PicklistValues industry = collection.picklistFieldValues.get('Industry');

        Assert.isNotNull(industry, 'legacy industry picklist loaded');
        Assert.areEqual(2, industry.values.size(), 'legacy industry assigned values');
        Assert.areEqual('Finance', industry.values[0].value, 'legacy first value');
        Assert.areEqual('Tech', industry.values[1].value, 'legacy second value');
        Assert.areEqual('Finance', industry.defaultValue.value, 'legacy industry default');
        Assert.isFalse(containsValue(industry.values, 'Agriculture'), 'agriculture is not assigned to legacy');
    }

    @IsTest
    static void masterRecordTypeKeepsAllIndustryValues() {
        ConnectApi.PicklistValuesCollection collection = ConnectApi.RecordUi.getPicklistValuesByRecordType('Account', '012000000000000AAA');
        ConnectApi.PicklistValues industry = collection.picklistFieldValues.get('Industry');
        Assert.areEqual(33, industry.values.size(), 'master keeps the field union');
        Assert.isTrue(containsValue(industry.values, 'Agriculture'), 'master agriculture');
        Assert.isTrue(containsValue(industry.values, 'Tech'), 'master tech');
        Assert.isTrue(containsValue(industry.values, 'Finance'), 'master finance');
    }

    @IsTest
    static void invoiceRecordTypeChannelValuesAndDefault() {
        List<Schema.PicklistEntry> channels = Invoice__c.Channel__c.getDescribe().getPicklistValues();
        Assert.areEqual(3, channels.size(), 'invoice channel union size');
        Assert.areEqual('Partner', channels[2].getValue(), 'partner value');
        Assert.areEqual('Partner Channel', channels[2].getLabel(), 'partner label');
        Assert.isTrue(channels[1].isDefaultValue(), 'wholesale is the field default');
        Assert.isFalse(channels[0].isDefaultValue(), 'retail is not the field default');

        Id standardId = Invoice__c.SObjectType.getDescribe().getRecordTypeInfosByDeveloperName().get('StandardInvoice').getRecordTypeId();
        ConnectApi.PicklistValuesCollection collection = ConnectApi.RecordUi.getPicklistValuesByRecordType('Invoice__c', standardId);
        ConnectApi.PicklistValues channel = collection.picklistFieldValues.get('Channel__c');

        Assert.isNotNull(channel, 'invoice channel picklist loaded');
        Assert.areEqual(2, channel.values.size(), 'standard invoice assigned channel values');
        Assert.areEqual('Retail', channel.values[0].value, 'standard invoice first value');
        Assert.areEqual('Wholesale', channel.values[1].value, 'standard invoice second value');
        Assert.areEqual('Retail', channel.defaultValue.value, 'standard invoice channel default');
        Assert.isFalse(containsValue(channel.values, 'Partner'), 'partner is not assigned to standard invoice');
    }

    private static Boolean containsValue(List<ConnectApi.PicklistValue> values, String expected) {
        for (ConnectApi.PicklistValue entry : values) {
            if (entry.value == expected) {
                return true;
            }
        }
        return false;
    }
}
