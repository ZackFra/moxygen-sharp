@IsTest
private class CoverageWideCompatTest {
    public class Dto {
        public String alpha;
        public String zeta;
        public List<String> items;
    }

    @IsTest
    static void streamReaderNamesAreNullOutsideElements() {
        XmlStreamReader r = new XmlStreamReader('<a>t</a>');
        Assert.isNull(r.getLocalName());
        r.next();
        r.next();
        Assert.isNull(r.getLocalName());
        Assert.isNull(r.getNamespace());
        Assert.isNull(r.getPrefix());
    }

    @IsTest
    static void domKeepsLiteralPrefixedNames() {
        Dom.Document doc = new Dom.Document();
        Dom.XmlNode root = doc.createRootElement('r', null, null);
        Dom.XmlNode child = root.addChildElement('p:a', null, null);
        root.setAttribute('xmlns:p', 'urn:p');
        Assert.areEqual('p:a', child.getName());
        Assert.isNotNull(root.getChildElement('p:a', null));
        Assert.areEqual('urn:p', root.getAttribute('xmlns:p', null));
        Assert.areEqual('xmlns:p', root.getAttributeKeyAt(0));
        Assert.areEqual('<?xml version="1.0" encoding="UTF-8"?><r xmlns:p="urn:p"><p:a /></r>', doc.toXmlString());
    }

    @IsTest
    static void jsonKeyOrderMatchesOrg() {
        Map<String, String> m = new Map<String, String>{ 'b' => '1', 'a' => '2' };
        Assert.areEqual('{"a":"2","b":"1"}', JSON.serialize(m));
        Map<String, Object> o = new Map<String, Object>{ 'b' => '1', 'a' => '2' };
        Assert.areEqual('{"a":"2","b":"1"}', JSON.serialize(o));
        Assert.areEqual('{"attributes":{"type":"Contact"},"LastName":"L"}', JSON.serialize(new Contact(LastName = 'L')));
        Dto d = new Dto();
        Assert.areEqual('{"zeta":null,"items":null,"alpha":null}', JSON.serialize(d));
    }

    @IsTest
    static void jsonMembersIgnoreCaseAndReportBadLists() {
        Dto d = (Dto) JSON.deserialize('{"ALPHA":"x"}', Dto.class);
        Assert.areEqual('x', d.alpha);
        try {
            JSON.deserialize('{"items":"Name4"}', Dto.class);
            Assert.fail('expected error');
        } catch (JSONException e) {
            Assert.isTrue(e.getMessage().startsWith('Expected List<String> but found "Name4"'), e.getMessage());
        }
        Assert.areEqual('List<String>', ((Type) List<String>.class).getName());
    }

    @IsTest
    static void stringsKeepMarkupAndConcatenateNull() {
        String title = 'x';
        Assert.areEqual(17, '<title>x</title>!'.length());
        Assert.isTrue('<title>title</title>'.contains('</title>'));
        String missing;
        Assert.areEqual('v: null', 'v: ' + missing);
    }

    @IsTest
    static void staticResourceMetadataAndDescribe() {
        StaticResource res = [SELECT Body, ContentType FROM StaticResource WHERE Name = 'CoverageWideJson'];
        Assert.areEqual('application/json', res.ContentType);
        Assert.isFalse(Account.CreatedDate.getDescribe().isUpdateable());
        Assert.isTrue(Account.Name.getDescribe().isUpdateable());
        Account a = (Account) JSON.deserialize('{"BillingAddress":{"street":"Main"}}', Account.class);
        Assert.areEqual('Main', a.BillingAddress.getStreet());
    }
    @IsTest
    static void unknownDynamicFieldsThrow() {
        SObject a = new Account(Name = 'Foo');
        Integer failures = 0;
        try { a.get('Nope'); } catch (SObjectException e) { failures++; }
        try { a.getSObject('Nope'); } catch (SObjectException e) { failures++; }
        try { a.getSObjects('Nope'); } catch (SObjectException e) { failures++; }
        Assert.areEqual(3, failures);
        Assert.isNull(a.get('Phone'));
        Assert.isNull(a.getSObject('Parent'));
        Assert.isNull(a.getSObjects('Contacts'));
        try { Decimal d = (Decimal) a.get('Name'); Assert.fail('expected error'); } catch (TypeException e) { Assert.isNotNull(e.getMessage()); }
        List<Double> values = new Double[1];
        values[0] = (Double) a.get('AnnualRevenue');
        Assert.isNull(values[0]);
        Contact c = new Contact();
        c.putSObject('Account', null);
        Assert.isTrue(c.getPopulatedFieldsAsMap().containsKey('Account'));
    }

    @IsTest
    static void platformSemantics() {
        Assert.isTrue(Blob.valueOf('x') == Blob.valueOf('x'));
        Map<String, String> params = new Map<String, String>();
        Assert.areEqual('=null&', '=' + params.get('k') + '&');
        System.assertEquals(Blob.valueOf('x'), Blob.valueOf('x'));
        Assert.areEqual('Script-thrown exception', new DmlException().getMessage());
        String loose = '500000000000000000';
        Assert.isTrue(loose instanceof Id);
        Assert.areEqual(System.hashCode(new Map<String, Object>{ 'a' => 1 }), System.hashCode(new Map<String, Object>{ 'a' => 1 }));
        Assert.areEqual(1, [SELECT Id FROM Profile WHERE Name = 'Read Only'].size());
        Assert.isTrue([SELECT (SELECT Id FROM ManagedUsers) FROM User].size() > 0);
        Assert.areEqual(4, Case.Status.getDescribe().getPicklistValues().size());
        Account a = new Account(Name = 'x');
        insert a;
        Approval.lock(new List<String>{ a.Id });
        Assert.isTrue(Approval.isLocked(a.Id));
        Assert.isTrue(Approval.unlock(new List<String>{ a.Id })[0].isSuccess());
    }

    @IsTest
    static void doubleToDecimalKeepsShortestForm() {
        Decimal root = Math.sqrt(2);
        Assert.areEqual('1.4142135623730951', root.toPlainString());
        Decimal whole = Math.sqrt(16);
        Assert.areEqual('4.0', whole.toPlainString());
        Decimal pi = Math.PI;
        Assert.areEqual('3.141592653589793', pi.toPlainString());
        Double big = 10000000000.0;
        Decimal b = big;
        Assert.areEqual('10000000000', b.toPlainString());
        Double small = 0.0001;
        Decimal s = small;
        Assert.areEqual('0.00010', s.toPlainString());
        Decimal tiny = Decimal.valueOf('-0.00000012');
        Assert.areEqual('-1.2E-7', tiny + '');
        Assert.areEqual('-1.2E-7', String.valueOf(tiny));
    }

    @IsTest
    static void fieldDefinitionsMatchLikePatterns() {
        String pattern = '%Opportunit%';
        Assert.isTrue([SELECT QualifiedApiName FROM FieldDefinition WHERE EntityDefinition.QualifiedApiName LIKE :pattern].size() > 0);
    }
}
