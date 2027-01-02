@IsTest
private class CoverageDescribeMetaTest {
    private static CoverageDescribe__c gadget(String title) {
        return new CoverageDescribe__c(Name = 'Gadget', Title__c = title);
    }

    private static CoverageDescribe__c load(Id recordId) {
        return [SELECT Title__c, Sku__c, Price__c, Active__c, Maker__c, Motto__c, Built__c, Seq__c, Color__c FROM CoverageDescribe__c WHERE Id = :recordId];
    }

    private static void assertRejected(Database.SaveResult result, String code, String field) {
        Assert.isFalse(result.isSuccess(), 'expected ' + code);
        Database.Error error = result.getErrors()[0];
        Assert.areEqual(code, error.getStatusCode(), 'status code');
        Assert.areEqual(field, error.getFields()[0], 'error field');
    }

    @IsTest
    static void objectLabelsAndCustomSetting() {
        Schema.DescribeSObjectResult describe = CoverageDescribe__c.SObjectType.getDescribe();
        Assert.areEqual('Gadget', describe.getLabel(), 'object label');
        Assert.areEqual('Gadgetry', describe.getLabelPlural(), 'plural label');
        Assert.areEqual('Gadgetry', describe.getPluralLabel(), 'plural alias');
        Assert.isFalse(describe.isCustomSetting(), 'not a setting');
        Assert.isTrue(CoverageSetting__c.SObjectType.getDescribe().isCustomSetting(), 'custom setting');
        Assert.areEqual('Gadget Title', describe.fields.getMap().get('Name').getDescribe().getLabel(), 'name label');
    }

    @IsTest
    static void fieldSizesAndLabels() {
        Schema.DescribeFieldResult title = CoverageDescribe__c.Title__c.getDescribe();
        Assert.areEqual('Gadget Headline', title.getLabel(), 'label');
        Assert.areEqual(10, title.getLength(), 'length');
        Assert.areEqual(30, title.getByteLength(), 'byte length');
        Assert.areEqual(0, title.getPrecision(), 'text precision');
        Assert.areEqual(0, title.getDigits(), 'digits');
        Assert.areEqual('Keep it short & sweet', title.getInlineHelpText(), 'help');
        Assert.isFalse(title.isNillable(), 'required');
        Assert.isFalse(title.isPermissionable(), 'required not permissionable');
        Assert.areEqual('Title__c', title.getLocalName(), 'local name');
        Assert.areEqual('Title__c', title.getSObjectField().getDescribe().getName(), 'token');

        Schema.DescribeFieldResult price = CoverageDescribe__c.Price__c.getDescribe();
        Assert.areEqual(10, price.getPrecision(), 'precision');
        Assert.areEqual(2, price.getScale(), 'scale');
        Assert.areEqual(0, price.getLength(), 'number length');
        Assert.isTrue(price.isNillable(), 'optional');
        Assert.isNull(price.getInlineHelpText(), 'no help');

        Assert.areEqual(80, CoverageDescribe__c.Contact__c.getDescribe().getLength(), 'email length');
        Schema.DescribeFieldResult notes = CoverageDescribe__c.Notes__c.getDescribe();
        Assert.areEqual(1000, notes.getLength(), 'long text');
        Assert.isFalse(notes.isFilterable(), 'long text filter');
        Assert.isTrue(CoverageDescribe__c.Body__c.getDescribe().isHtmlFormatted(), 'html');
        Schema.DescribeFieldResult parent = CoverageDescribe__c.Parent__c.getDescribe();
        Assert.areEqual(18, parent.getByteLength(), 'lookup bytes');
        Assert.isTrue(parent.isRestrictedDelete(), 'restrict');
        Assert.isFalse(parent.isCascadeDelete(), 'no cascade');
    }

    @IsTest
    static void soapTypes() {
        Schema.SoapType soap = CoverageDescribe__c.Title__c.getDescribe().getSoapType();
        Assert.areEqual(Schema.SoapType.STRING, soap, 'string');
        Assert.areEqual(Schema.SoapType.DOUBLE, CoverageDescribe__c.Price__c.getDescribe().getSoapType(), 'double');
        Assert.areEqual(Schema.SoapType.BOOLEAN, CoverageDescribe__c.Active__c.getDescribe().getSoapType(), 'boolean');
        Assert.areEqual(Schema.SoapType.DATE, CoverageDescribe__c.Built__c.getDescribe().getSoapType(), 'date');
        Assert.areEqual(Schema.SoapType.ID, CoverageDescribe__c.Parent__c.getDescribe().getSoapType(), 'id');
    }

    @IsTest
    static void flagsAndDefaults() {
        Schema.DescribeFieldResult sku = CoverageDescribe__c.Sku__c.getDescribe();
        Assert.isTrue(sku.isUnique(), 'unique');
        Assert.isFalse(sku.isCaseSensitive(), 'insensitive');
        Assert.isTrue(sku.isExternalID(), 'external');
        Assert.isTrue(sku.isIdLookup(), 'id lookup');
        Schema.DescribeFieldResult token = CoverageDescribe__c.Token__c.getDescribe();
        Assert.isTrue(token.isCaseSensitive(), 'sensitive');
        Assert.isFalse(token.isExternalID(), 'not external');
        Assert.isFalse(token.isIdLookup(), 'not id lookup');

        Schema.DescribeFieldResult seq = CoverageDescribe__c.Seq__c.getDescribe();
        Assert.isTrue(seq.isAutoNumber(), 'auto number');
        Assert.isFalse(seq.isCreateable(), 'auto number read only');
        Assert.isTrue(CoverageDescribe__c.Color__c.getDescribe().isRestrictedPicklist(), 'restricted');
        Assert.isFalse(CoverageDescribe__c.Free__c.getDescribe().isRestrictedPicklist(), 'free');

        Assert.isNull(CoverageDescribe__c.Maker__c.getDescribe().getDefaultValue(), 'text default');
        Assert.areEqual('"Acme"', CoverageDescribe__c.Maker__c.getDescribe().getDefaultValueFormula(), 'literal is a formula');
        Assert.areEqual('9.5', CoverageDescribe__c.Price__c.getDescribe().getDefaultValueFormula(), 'number default');
        Assert.areEqual(true, CoverageDescribe__c.Active__c.getDescribe().getDefaultValue(), 'checkbox default');
        Assert.areEqual('Red', CoverageDescribe__c.Color__c.getDescribe().getDefaultValue(), 'picklist default');
        Schema.DescribeFieldResult built = CoverageDescribe__c.Built__c.getDescribe();
        Assert.areEqual('TODAY()', built.getDefaultValueFormula(), 'formula');
        Assert.isNull(built.getDefaultValue(), 'formula has no literal');
        Assert.isTrue(built.isDefaultedOnCreate(), 'defaulted');
    }

    @IsTest
    static void requiredFields() {
        try {
            insert new CoverageDescribe__c(Name = 'Missing');
            Assert.fail('expected failure');
        } catch (DmlException error) {
            Assert.areEqual(StatusCode.REQUIRED_FIELD_MISSING, error.getDmlType(0), 'dml type');
            Assert.isTrue(error.getMessage().contains('REQUIRED_FIELD_MISSING, Required fields are missing: [Title__c]'), 'message');
        }
        insert new CoverageDescribe__c(Name = 'fix');
        CoverageDescribe__c record = gadget('ok');
        insert record;
        update new CoverageDescribe__c(Id = record.Id, Maker__c = 'Other');
        assertRejected(Database.update(new CoverageDescribe__c(Id = record.Id, Title__c = null), false), StatusCode.REQUIRED_FIELD_MISSING, 'Title__c');
    }

    @IsTest
    static void textLength() {
        insert gadget('0123456789');
        assertRejected(Database.insert(gadget('01234567890'), false), StatusCode.STRING_TOO_LONG, 'Title__c');
        Database.DMLOptions options = new Database.DMLOptions();
        options.allowFieldTruncation = true;
        CoverageDescribe__c record = gadget('01234567890');
        Database.insert(record, options);
        Assert.areEqual('0123456789', load(record.Id).Title__c, 'truncated');
    }

    @IsTest
    static void uniqueValues() {
        CoverageDescribe__c first = gadget('a');
        first.Sku__c = 'ABC';
        first.Token__c = 'Tok';
        first.Serial__c = 7;
        insert first;
        update first;

        CoverageDescribe__c second = gadget('b');
        second.Sku__c = 'abc';
        assertRejected(Database.insert(second, false), StatusCode.DUPLICATE_VALUE, 'Sku__c');
        second.Sku__c = 'XYZ';
        second.Serial__c = 7.0;
        assertRejected(Database.insert(second, false), StatusCode.DUPLICATE_VALUE, 'Serial__c');
        second.Serial__c = 8;
        second.Token__c = 'tok';
        insert second;
        assertRejected(Database.update(new CoverageDescribe__c(Id = second.Id, Token__c = 'Tok'), false), StatusCode.DUPLICATE_VALUE, 'Token__c');

        CoverageDescribe__c viaUpsert = new CoverageDescribe__c(Sku__c = 'ABC', Title__c = 'up');
        upsert viaUpsert Sku__c;
        Assert.areEqual('up', load(first.Id).Title__c, 'upsert matched');
    }

    @IsTest
    static void restrictedPicklists() {
        CoverageDescribe__c record = gadget('a');
        record.Color__c = 'Green';
        assertRejected(Database.insert(record, false), StatusCode.INVALID_OR_NULL_FOR_RESTRICTED_PICKLIST, 'Color__c');
        record.Color__c = 'Blue';
        record.Tags__c = 'New;Old';
        assertRejected(Database.insert(record, false), StatusCode.INVALID_OR_NULL_FOR_RESTRICTED_PICKLIST, 'Tags__c');
        record.Tags__c = 'New;Sale';
        record.Free__c = 'Anything';
        insert record;
        assertRejected(Database.update(new CoverageDescribe__c(Id = record.Id, Color__c = 'Pink'), false), StatusCode.INVALID_OR_NULL_FOR_RESTRICTED_PICKLIST, 'Color__c');
    }

    @IsTest
    static void defaultsOnInsert() {
        CoverageDescribe__c record = gadget('a');
        insert record;
        Assert.areEqual('Acme', CoverageDescribeLog.beforeMaker, 'default before trigger');
        CoverageDescribe__c stored = load(record.Id);
        Assert.areEqual('Acme', stored.Maker__c, 'text');
        Assert.areEqual(9.5, stored.Price__c, 'number');
        Assert.areEqual(true, stored.Active__c, 'checkbox');
        Assert.areEqual('Red', stored.Color__c, 'picklist');
        Assert.areEqual('Made here', stored.Motto__c, 'text formula');
        Assert.areEqual(Date.today(), stored.Built__c, 'date formula');

        CoverageDescribe__c chosen = gadget('b');
        chosen.Maker__c = null;
        chosen.Active__c = false;
        upsert chosen;
        stored = load(chosen.Id);
        Assert.isNull(stored.Maker__c, 'explicit null kept');
        Assert.areEqual(false, stored.Active__c, 'explicit false kept');
        Assert.areEqual('Red', stored.Color__c, 'upsert default');
        update new CoverageDescribe__c(Id = chosen.Id, Title__c = 'c');
        Assert.isNull(load(chosen.Id).Maker__c, 'no default on update');
    }

    @IsTest
    static void autoNumbers() {
        CoverageDescribe__c first = gadget('a');
        insert first;
        Assert.isNull(CoverageDescribeLog.beforeSeq, 'not in before trigger');
        Assert.areEqual('G-0005', CoverageDescribeLog.afterSeq, 'in after trigger');
        Assert.areEqual('G-0005', load(first.Id).Seq__c, 'stored');
        CoverageDescribe__c second = gadget('b');
        Database.insert(new List<CoverageDescribe__c>{ gadget('banned'), second }, false);
        Assert.areEqual('G-0006', load(second.Id).Seq__c, 'next');

        CoverageTicket__c ticket = new CoverageTicket__c();
        insert ticket;
        Id ticketId = ticket.Id;
        CoverageTicket__c saved = [SELECT Name FROM CoverageTicket__c WHERE Id = :ticketId];
        Assert.areEqual('TKT-100', saved.Name, 'name auto number');
        Assert.isTrue(CoverageTicket__c.SObjectType.getDescribe().fields.getMap().get('Name').getDescribe().isAutoNumber(), 'name flag');
    }

    @IsTest
    static void partialSuccess() {
        CoverageDescribe__c one = gadget('one');
        one.Sku__c = 'S1';
        CoverageDescribe__c two = gadget('two');
        two.Sku__c = 's1';
        CoverageDescribe__c three = gadget('banned');
        three.Sku__c = 'S3';
        CoverageDescribe__c four = gadget('four');
        four.Sku__c = 'S3';
        List<Database.SaveResult> results = Database.insert(new List<CoverageDescribe__c>{ one, two, gadget(null), three, four }, false);
        Assert.isTrue(results[0].isSuccess(), 'first');
        assertRejected(results[1], StatusCode.DUPLICATE_VALUE, 'Sku__c');
        assertRejected(results[2], StatusCode.REQUIRED_FIELD_MISSING, 'Title__c');
        Assert.areEqual(StatusCode.FIELD_CUSTOM_VALIDATION_EXCEPTION, results[3].getErrors()[0].getStatusCode(), 'rule');
        Assert.isTrue(results[4].isSuccess(), 'value freed by rejected row');

        List<Database.UpsertResult> upserts = Database.upsert(new List<CoverageDescribe__c>{
            new CoverageDescribe__c(Id = one.Id, Title__c = 'far too long'), gadget('five')
        }, false);
        Assert.isFalse(upserts[0].isSuccess(), 'upsert rejected');
        Assert.isTrue(upserts[1].isCreated(), 'upsert created');
        Assert.areEqual(3, [SELECT Id FROM CoverageDescribe__c].size(), 'saved rows');
    }
}
