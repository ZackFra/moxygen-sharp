@IsTest
private class CoverageDependentPicklistTest {
    @IsTest
    static void independentPicklistsAreNotDependent() {
        Schema.DescribeFieldResult channel = Invoice__c.Channel__c.getDescribe();
        Schema.DescribeFieldResult industry = Account.Industry.getDescribe();

        Assert.isFalse(channel.isDependentPicklist(), 'channel is independent');
        Assert.areEqual(null, channel.getController(), 'channel has no controller');
        Assert.isFalse(industry.isDependentPicklist(), 'industry is independent');
        Assert.areEqual(null, industry.getController(), 'industry has no controller');
    }

    @IsTest
    static void dependentDescribeReturnsControllerAndEveryActiveValue() {
        Schema.DescribeFieldResult fulfillment = Invoice__c.SObjectType.getDescribe().fields.getMap().get('Fulfillment__c').getDescribe();
        Assert.isTrue(fulfillment.isDependentPicklist(), 'fulfillment is dependent');
        Assert.areEqual('Channel__c', fulfillment.getController().getDescribe().getName(), 'channel controller');

        List<Schema.PicklistEntry> values = fulfillment.getPicklistValues();
        Assert.areEqual(4, values.size(), 'dependent describe keeps every active value');
        Assert.areEqual('StorePickup', values[0].getValue(), 'first dependent value');
        Assert.areEqual('Store Pickup', values[0].getLabel(), 'first dependent label');
        Assert.areEqual('Freight', values[1].getValue(), 'second dependent value');
        Assert.areEqual('Dropship', values[2].getValue(), 'third dependent value');
        Assert.areEqual('AnyChannel', values[3].getValue(), 'fourth dependent value');
        Assert.isTrue(values[0].isActive(), 'dependent values stay active');
    }

    @IsTest
    static void jsonSerializePicklistEntryIncludesValidFor() {
        Schema.PicklistEntry industry = Account.Industry.getDescribe().getPicklistValues()[0];
        Map<String, Object> independent = (Map<String, Object>) JSON.deserializeUntyped(JSON.serialize(industry));
        Assert.areEqual('Agriculture', independent.get('value'), 'independent value');
        Assert.areEqual('Agriculture', independent.get('label'), 'independent label');
        Assert.areEqual(true, independent.get('active'), 'independent active');
        Assert.areEqual(false, independent.get('defaultValue'), 'independent default');
        Assert.isTrue(independent.containsKey('validFor'), 'independent serialize includes validFor');
        Assert.areEqual(null, independent.get('validFor'), 'independent validFor is null');
        Assert.isFalse(independent.containsKey('ValidFor'), 'independent serialize omits ValidFor');
        Assert.areEqual(5, independent.size(), 'independent picklist entry json keys');

        List<Schema.PicklistEntry> fulfillment = Invoice__c.SObjectType.getDescribe().fields.getMap().get('Fulfillment__c').getDescribe().getPicklistValues();
        Map<String, Object> storePickup = (Map<String, Object>) JSON.deserializeUntyped(JSON.serialize(fulfillment[0]));
        Assert.isFalse(storePickup.containsKey('ValidFor'), 'dependent serialize omits ValidFor');
        Assert.areEqual(5, storePickup.size(), 'dependent picklist entry json keys');
        Map<String, Object> freight = (Map<String, Object>) JSON.deserializeUntyped(JSON.serialize(fulfillment[1]));
        Map<String, Object> dropship = (Map<String, Object>) JSON.deserializeUntyped(JSON.serialize(fulfillment[2]));
        Map<String, Object> anyChannel = (Map<String, Object>) JSON.deserializeUntyped(JSON.serialize(fulfillment[3]));

        Assert.areEqual('wA==', (String) storePickup.get('validFor'), 'store pickup valid for retail and wholesale');
        Assert.areEqual('QA==', (String) freight.get('validFor'), 'freight valid for wholesale');
        Assert.areEqual('IA==', (String) dropship.get('validFor'), 'dropship valid for partner');
        Assert.areEqual('4A==', (String) anyChannel.get('validFor'), 'any channel valid for all controllers');

        Assert.isTrue(validForBit((String) storePickup.get('validFor'), 0), 'store pickup bit 0 retail');
        Assert.isTrue(validForBit((String) storePickup.get('validFor'), 1), 'store pickup bit 1 wholesale');
        Assert.isFalse(validForBit((String) storePickup.get('validFor'), 2), 'store pickup bit 2 partner');
        Assert.isFalse(validForBit((String) freight.get('validFor'), 0), 'freight not retail');
        Assert.isTrue(validForBit((String) freight.get('validFor'), 1), 'freight wholesale');
        Assert.isTrue(validForBit((String) dropship.get('validFor'), 2), 'dropship partner');
    }

    @IsTest
    static void checkboxControllerUsesSoapBitOrder() {
        Schema.DescribeFieldResult reason = Invoice__c.SObjectType.getDescribe().fields.getMap().get('RushReason__c').getDescribe();
        Assert.isTrue(reason.isDependentPicklist(), 'rush reason is dependent');
        Assert.areEqual('Rush__c', reason.getController().getDescribe().getName(), 'rush checkbox controller');

        List<Schema.PicklistEntry> values = reason.getPicklistValues();
        Assert.areEqual(3, values.size(), 'checkbox dependent keeps every active value');

        Map<String, Object> standard = (Map<String, Object>) JSON.deserializeUntyped(JSON.serialize(values[0]));
        Map<String, Object> overnight = (Map<String, Object>) JSON.deserializeUntyped(JSON.serialize(values[1]));
        Map<String, Object> either = (Map<String, Object>) JSON.deserializeUntyped(JSON.serialize(values[2]));

        Assert.areEqual('gA==', (String) standard.get('validFor'), 'unchecked is bit 0');
        Assert.areEqual('QA==', (String) overnight.get('validFor'), 'checked is bit 1');
        Assert.areEqual('wA==', (String) either.get('validFor'), 'either uses both checkbox bits');
        Assert.isTrue(validForBit((String) standard.get('validFor'), 0), 'standard valid when unchecked');
        Assert.isFalse(validForBit((String) standard.get('validFor'), 1), 'standard invalid when checked');
        Assert.isFalse(validForBit((String) overnight.get('validFor'), 0), 'overnight invalid when unchecked');
        Assert.isTrue(validForBit((String) overnight.get('validFor'), 1), 'overnight valid when checked');
    }

    @IsTest
    static void connectApiFillsControllerValuesAndValidFor() {
        Id standardId = Invoice__c.SObjectType.getDescribe().getRecordTypeInfosByDeveloperName().get('StandardInvoice').getRecordTypeId();
        ConnectApi.PicklistValuesCollection collection = ConnectApi.RecordUi.getPicklistValuesByRecordType('Invoice__c', standardId);

        ConnectApi.PicklistValues channel = collection.picklistFieldValues.get('Channel__c');
        Assert.areEqual(0, channel.controllerValues.size(), 'independent controllerValues stay empty');
        Assert.areEqual(0, channel.values[0].validFor.size(), 'independent ConnectApi validFor stays empty');

        ConnectApi.PicklistValues fulfillment = collection.picklistFieldValues.get('Fulfillment__c');
        Assert.areEqual(3, fulfillment.controllerValues.size(), 'channel controller values');
        Assert.areEqual(0, fulfillment.controllerValues.get('Retail'), 'retail index');
        Assert.areEqual(1, fulfillment.controllerValues.get('Wholesale'), 'wholesale index');
        Assert.areEqual(2, fulfillment.controllerValues.get('Partner'), 'partner index');
        Assert.areEqual(4, fulfillment.values.size(), 'record type without fulfillment assignment keeps every value');

        ConnectApi.PicklistValue storePickup = findValue(fulfillment.values, 'StorePickup');
        ConnectApi.PicklistValue freight = findValue(fulfillment.values, 'Freight');
        ConnectApi.PicklistValue dropship = findValue(fulfillment.values, 'Dropship');
        ConnectApi.PicklistValue anyChannel = findValue(fulfillment.values, 'AnyChannel');
        Assert.areEqual(2, storePickup.validFor.size(), 'store pickup controlling indexes');
        Assert.areEqual(0, storePickup.validFor[0], 'store pickup retail');
        Assert.areEqual(1, storePickup.validFor[1], 'store pickup wholesale');
        Assert.areEqual(1, freight.validFor.size(), 'freight controlling indexes');
        Assert.areEqual(1, freight.validFor[0], 'freight wholesale');
        Assert.areEqual(2, dropship.validFor[0], 'dropship partner');
        Assert.areEqual(3, anyChannel.validFor.size(), 'any channel controlling indexes');
        Assert.areEqual(0, anyChannel.validFor[0], 'any channel retail');
        Assert.areEqual(1, anyChannel.validFor[1], 'any channel wholesale');
        Assert.areEqual(2, anyChannel.validFor[2], 'any channel partner');

        ConnectApi.PicklistValues reason = collection.picklistFieldValues.get('RushReason__c');
        Assert.areEqual(0, reason.controllerValues.get('false'), 'checkbox false index');
        Assert.areEqual(1, reason.controllerValues.get('true'), 'checkbox true index');
        Assert.areEqual(0, findValue(reason.values, 'Standard').validFor[0], 'standard valid for false');
        Assert.areEqual(1, findValue(reason.values, 'Overnight').validFor[0], 'overnight valid for true');
        Assert.areEqual(2, findValue(reason.values, 'Either').validFor.size(), 'either valid for both checkbox values');
    }

    @IsTest
    static void dmlRejectsDependentValueInvalidForController() {
        Invoice__c invoice = new Invoice__c(
            Name = 'Invalid Dependency',
            Channel__c = 'Retail',
            Fulfillment__c = 'Freight',
            Rush__c = false,
            RushReason__c = 'Overnight'
        );
        Database.SaveResult result = Database.insert(invoice, false);
        Assert.isFalse(result.isSuccess(), 'invalid dependent values rejected');
        Set<String> fields = new Set<String>();
        for (Database.Error e : result.getErrors()) {
            Assert.areEqual(StatusCode.INVALID_OR_NULL_FOR_RESTRICTED_PICKLIST, e.getStatusCode(), e.getMessage());
            fields.addAll(e.getFields());
        }
        Assert.isTrue(fields.contains('Fulfillment__c'), 'channel dependency');
        Assert.isTrue(fields.contains('RushReason__c'), 'checkbox dependency');
    }

    private static ConnectApi.PicklistValue findValue(List<ConnectApi.PicklistValue> values, String expected) {
        for (ConnectApi.PicklistValue entry : values) {
            if (entry.value == expected) {
                return entry;
            }
        }
        return null;
    }

    private static Boolean validForBit(String validFor, Integer bitIndex) {
        String hex = EncodingUtil.convertToHex(EncodingUtil.base64Decode(validFor));
        Integer byteIndex = bitIndex / 8;
        Integer bitInByte = Math.mod(bitIndex, 8);
        Integer start = byteIndex * 2;
        Integer value = hexByte(hex.substring(start, start + 2));
        Integer mask = 1;
        for (Integer i = 0; i < (7 - bitInByte); i++) {
            mask = mask * 2;
        }
        return Math.mod(value / mask, 2) > 0;
    }

    private static Integer hexByte(String pair) {
        return hexDigit(pair.substring(0, 1)) * 16 + hexDigit(pair.substring(1, 2));
    }

    private static Integer hexDigit(String digit) {
        if (digit == '0') return 0;
        if (digit == '1') return 1;
        if (digit == '2') return 2;
        if (digit == '3') return 3;
        if (digit == '4') return 4;
        if (digit == '5') return 5;
        if (digit == '6') return 6;
        if (digit == '7') return 7;
        if (digit == '8') return 8;
        if (digit == '9') return 9;
        if (digit == 'a' || digit == 'A') return 10;
        if (digit == 'b' || digit == 'B') return 11;
        if (digit == 'c' || digit == 'C') return 12;
        if (digit == 'd' || digit == 'D') return 13;
        if (digit == 'e' || digit == 'E') return 14;
        return 15;
    }
}
